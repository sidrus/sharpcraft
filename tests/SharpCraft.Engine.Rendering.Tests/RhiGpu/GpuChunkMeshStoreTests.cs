using System.Diagnostics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SharpCraft.Engine.Rendering.Chunks;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class GpuChunkMeshStoreTests(GpuDeviceFixture fixture)
{
    private const int FloatsPerVertex = 8;

    private static readonly TimeSpan _meshingTimeout = TimeSpan.FromSeconds(10);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void PrepareUploads_WhenDirtyChunkIsMeshed_ShouldCopyTheMeshIntoItsBuffers(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var mesh = CreateMesh();
        var chunk = CreateDirtyChunk(mesh);
        using var store = new GpuChunkMeshStore(device, CreateMeshManager(chunk));
        var vertexBytes = mesh.Vertices.Length * sizeof(float);
        var indexBytes = mesh.Indices.Length * sizeof(uint);
        var vertexReadback = device.CreateBuffer(new BufferDesc(vertexBytes, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Vertex readback");
        var indexReadback = device.CreateBuffer(new BufferDesc(indexBytes, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Index readback");

        store.Update([chunk]);
        var upload = UploadUntilMeshed(device, store).Single();
        var commands = device.BeginFrame();
        commands.CopyBuffer(upload.Mesh.Vertices, 0, vertexReadback, 0, vertexBytes);
        commands.CopyBuffer(upload.Mesh.Indices, 0, indexReadback, 0, indexBytes);
        device.EndFrame(commands);
        device.WaitIdle();
        var vertices = MemoryMarshal.Cast<byte, float>(device.MapBuffer(vertexReadback)).ToArray();
        var indices = MemoryMarshal.Cast<byte, uint>(device.MapBuffer(indexReadback)).ToArray();
        device.Release(vertexReadback);
        device.Release(indexReadback);

        vertices.Should().Equal(mesh.Vertices);
        indices.Should().Equal(mesh.Indices);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Update_WhenChunkIsUnloaded_ShouldReleaseItsMesh(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var chunk = CreateDirtyChunk(CreateMesh());
        using var store = new GpuChunkMeshStore(device, CreateMeshManager(chunk));
        store.Update([chunk]);
        UploadUntilMeshed(device, store);

        store.Update([]);
        for (var frame = 0; frame < 2; frame++)
        {
            device.EndFrame(device.BeginFrame());
        }

        store.Meshes.Should().BeEmpty();
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void PrepareUploads_WhenChunkCompletesMeshingTwice_ShouldUploadOnlyItsResidentMesh(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var chunk = CreateDirtyChunk(CreateMesh());
        var meshManager = CreateMeshManager(chunk);
        using var store = new GpuChunkMeshStore(device, meshManager);
        MeshToCompletion(meshManager, chunk);
        MeshToCompletion(meshManager, chunk);

        var commands = device.BeginFrame();
        var uploads = store.PrepareUploads();
        device.EndFrame(commands);

        uploads.Select(upload => upload.Mesh).Should().Equal(store.Meshes);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static void MeshToCompletion(ChunkMeshManager meshManager, IChunk chunk)
    {
        meshManager.Enqueue(chunk);
        meshManager.Process();
        var clock = Stopwatch.StartNew();
        while (meshManager.ProcessingChunksCount > 0)
        {
            if (clock.Elapsed > _meshingTimeout)
            {
                throw new TimeoutException($"The chunk was not meshed within {_meshingTimeout}.");
            }

            Thread.Sleep(1);
        }
    }

    private static ChunkMeshManager CreateMeshManager(IChunk chunk)
    {
        var world = Substitute.For<IWorld>();
        world.GetLoadedChunks().Returns([chunk]);
        return new ChunkMeshManager(world, (_, _, _) => { }, NullLogger<ChunkMeshManager>.Instance);
    }

    private static IReadOnlyList<ChunkUpload> UploadUntilMeshed(IGpuDevice device, GpuChunkMeshStore store)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < _meshingTimeout)
        {
            var commands = device.BeginFrame();
            var uploads = store.PrepareUploads();
            foreach (var upload in uploads)
            {
                upload.Record(commands);
            }

            commands.Barrier([], uploads.SelectMany(TransitionToCopySource).ToArray(), []);
            device.EndFrame(commands);
            if (uploads.Count > 0)
            {
                return uploads;
            }

            Thread.Sleep(1);
        }

        throw new TimeoutException($"No chunk mesh was uploaded within {_meshingTimeout}.");
    }

    private static IEnumerable<BufferBarrier> TransitionToCopySource(ChunkUpload upload) =>
    [
        new BufferBarrier(upload.Mesh.Vertices, BarrierSync.Copy, BarrierSync.Copy, BarrierAccess.CopyDest, BarrierAccess.CopySource),
        new BufferBarrier(upload.Mesh.Indices, BarrierSync.Copy, BarrierSync.Copy, BarrierAccess.CopyDest, BarrierAccess.CopySource)
    ];

    private IChunkMesh CreateMesh()
    {
        var vertexCount = _faker.Random.Int(1, 500);
        var mesh = Substitute.For<IChunkMesh>();
        mesh.Vertices.Returns(_faker.Make(vertexCount * FloatsPerVertex, () => _faker.Random.Float(-100, 100)).ToArray());
        mesh.Indices.Returns(_faker.Make(_faker.Random.Int(1, 1000), () => _faker.Random.UInt(0, (uint)vertexCount - 1)).ToArray());
        return mesh;
    }

    private IChunk CreateDirtyChunk(IChunkMesh mesh)
    {
        var chunk = Substitute.For<IChunk>();
        chunk.X.Returns(_faker.Random.Int(-100, 100));
        chunk.Z.Returns(_faker.Random.Int(-100, 100));
        chunk.IsDirty.Returns(true);
        chunk.OpaqueMesh.Returns(mesh);
        return chunk;
    }
}
