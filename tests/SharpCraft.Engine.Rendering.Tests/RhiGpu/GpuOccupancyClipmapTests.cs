using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using NSubstitute;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.SkyVisibility;
using SharpCraft.Engine.Rhi;
using SharpCraft.Engine.Universe;
using SharpCraft.Rendering.TestSupport;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Numerics;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class GpuOccupancyClipmapTests(GpuDeviceFixture fixture) : IDisposable
{
    private const float DistanceTolerance = 1e-3f;
    private const int ConstantBufferAlignment = 256;

    private static readonly ResourceLocation _stone = new("test", "stone");
    private static readonly BufferAccess _untouched = new(BarrierSync.None, BarrierAccess.NoAccess);
    private static readonly ShaderManifestEntry _trace = new("sky_visibility_probe_Trace", "SkyVisibilityProbe.hlsl", "CSTrace", ShaderStage.Compute, []);

    private readonly Faker _faker = new();
    private readonly World _world = CreateWorld();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Stage_WhenUploadPassRunsAfterSetChunk_ShouldFillTheBufferWithEveryLevel(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var camera = CreateCamera();
        var chunk = FillChunkNear(camera);
        var clipmap = new OccupancyClipmap();
        clipmap.Recenter(camera);
        clipmap.SetChunk(ChunkOccupancy.Build(chunk));
        using var gpuClipmap = new GpuOccupancyClipmap(device);

        var words = UploadAndReadBack(device, gpuClipmap, clipmap);

        uint[] expected = [.. clipmap.ReadLevel(0), .. clipmap.ReadLevel(1), .. clipmap.ReadLevel(2)];
        words.Should().Equal(expected);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Stage_WhenClipmapIsUnchangedSinceTheLastStage_ShouldReturnNull(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var camera = CreateCamera();
        var chunk = FillChunkNear(camera);
        var clipmap = new OccupancyClipmap();
        clipmap.Recenter(camera);
        clipmap.SetChunk(ChunkOccupancy.Build(chunk));
        using var gpuClipmap = new GpuOccupancyClipmap(device);
        UploadAndReadBack(device, gpuClipmap, clipmap);

        var commands = device.BeginFrame();
        var upload = gpuClipmap.Stage(clipmap);
        device.EndFrame(commands);

        upload.Should().BeNull();
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Stage_WhenTheUploadedBufferIsTracedTowardAPlacedBlock_ShouldReturnTheBlockEntryDistance(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var chunk = _world.GetOrCreateChunk(new Vector2<int>(_faker.Random.Int(-20, 20), _faker.Random.Int(-20, 20)));
        var block = new Vector3(
            (chunk.X * Chunk.Size) + _faker.Random.Int(0, Chunk.Size - 1),
            _faker.Random.Int(40, 200),
            (chunk.Z * Chunk.Size) + _faker.Random.Int(0, Chunk.Size - 1));
        _world.SetBlock((int)block.X, (int)block.Y, (int)block.Z, _stone);
        var direction = CreateDirection();
        var target = block + new Vector3(_faker.Random.Float(0.1f, 0.9f), _faker.Random.Float(0.1f, 0.9f), _faker.Random.Float(0.1f, 0.9f));
        var origin = target - (direction * _faker.Random.Float(3.0f, 10.0f));
        var clipmap = new OccupancyClipmap();
        clipmap.Recenter(origin);
        clipmap.SetChunk(ChunkOccupancy.Build(chunk));
        using var gpuClipmap = new GpuOccupancyClipmap(device);
        UploadAndReadBack(device, gpuClipmap, clipmap);

        var distance = Trace(device, gpuClipmap.CreateLighting(clipmap), origin, direction);

        distance.Should().BeApproximately(CalculateEntryDistance(origin, direction, block), DistanceTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    public void Dispose()
    {
        foreach (var chunk in _world.GetLoadedChunks())
        {
            chunk.Dispose();
        }
    }

    private static World CreateWorld()
    {
        var blocks = new BlockRegistry();
        blocks.Register(_stone, new BlockDefinition(_stone, "Stone"));
        return new World(Substitute.For<IWorldGenerator>(), 0, blocks);
    }

    private static uint[] UploadAndReadBack(IGpuDevice device, GpuOccupancyClipmap gpuClipmap, OccupancyClipmap clipmap)
    {
        var readback = device.CreateBuffer(new BufferDesc(gpuClipmap.Desc.Size, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Occupancy readback");
        using var executor = new RenderGraphExecutor(device);
        var commands = device.BeginFrame();
        if (gpuClipmap.Stage(clipmap) is not { } upload)
        {
            device.EndFrame(commands);
            device.Release(readback);
            throw new InvalidOperationException("The clipmap staged no levels.");
        }

        var graph = new RenderGraph();
        var buffer = OccupancyUploadGraphPass.Add(graph, gpuClipmap, upload);
        graph.AddPass(
            "Occupancy readback",
            pass =>
            {
                pass.CopySource(buffer);
                pass.MarkSideEffects();
            },
            context => context.Commands.CopyBuffer(context.ResolveBuffer(buffer), 0, readback, 0, gpuClipmap.Desc.Size));
        executor.Execute(graph, commands);
        device.EndFrame(commands);
        device.WaitIdle();
        var words = MemoryMarshal.Cast<byte, uint>(device.MapBuffer(readback)).ToArray();
        device.Release(readback);
        return words;
    }

    private static float Trace(IGpuDevice device, OccupancyLighting lighting, Vector3 origin, Vector3 direction)
    {
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(new GpuProbe(device).CompileShader(_trace)), _trace.Name);
        var constants = new SkyVisibilityProbeConstants(
            lighting.Levels[0],
            lighting.Levels[1],
            lighting.Levels[2],
            origin,
            lighting.View.Value,
            direction,
            (uint)lighting.Levels.Count,
            0,
            0,
            0,
            0);
        var stored = new StorageReadback(device).Read((commands, output) =>
        {
            var upload = device.AllocateUpload(Marshal.SizeOf<SkyVisibilityProbeConstants>(), ConstantBufferAlignment);
            var bound = constants with { OutputIndex = output };
            MemoryMarshal.Write(upload.Span, in bound);
            commands.SetPipeline(pipeline);
            commands.SetConstantBuffer(upload);
            commands.Dispatch(1, 1, 1);
        });
        device.Release(pipeline);
        return stored.X;
    }

    private static float CalculateEntryDistance(Vector3 origin, Vector3 direction, Vector3 block)
    {
        var inverse = Vector3.One / direction;
        var toMin = (block - origin) * inverse;
        var toMax = (block + Vector3.One - origin) * inverse;
        var near = Vector3.Min(toMin, toMax);
        return MathF.Max(near.X, MathF.Max(near.Y, near.Z));
    }

    private Vector3 CreateCamera()
    {
        var chunk = new Vector2<int>(_faker.Random.Int(-20, 20), _faker.Random.Int(-20, 20));
        return new Vector3(
            (chunk.X * Chunk.Size) + _faker.Random.Float(0.0f, Chunk.Size),
            _faker.Random.Float(20.0f, 230.0f),
            (chunk.Y * Chunk.Size) + _faker.Random.Float(0.0f, Chunk.Size));
    }

    private Chunk FillChunkNear(Vector3 camera)
    {
        var chunk = _world.GetOrCreateChunk(new Vector2<int>((int)MathF.Floor(camera.X / Chunk.Size), (int)MathF.Floor(camera.Z / Chunk.Size)));
        var count = _faker.Random.Int(20, 200);
        for (var index = 0; index < count; index++)
        {
            var y = Math.Clamp((int)MathF.Floor(camera.Y) + _faker.Random.Int(-20, 20), 0, OccupancyClipmapLayout.WorldHeight - 1);
            chunk.SetBlock(_faker.Random.Int(0, Chunk.Size - 1), y, _faker.Random.Int(0, Chunk.Size - 1), _stone);
        }

        return chunk;
    }

    private Vector3 CreateDirection()
    {
        var components = _faker.Make(3, () => _faker.Random.Float(0.2f, 1.0f) * _faker.PickRandom(-1.0f, 1.0f));
        return Vector3.Normalize(new Vector3(components[0], components[1], components[2]));
    }
}
