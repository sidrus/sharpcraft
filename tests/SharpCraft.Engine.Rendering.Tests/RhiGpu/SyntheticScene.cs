using System.Diagnostics;
using System.Numerics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Rendering.Chunks;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.Textures;
using SharpCraft.Engine.Rhi;
using SharpCraft.Engine.Universe;
using SharpCraft.Rendering.TestSupport;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Numerics;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.UI;
using SharpCraft.Sdk.Universe;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// A fixed block world of three by three chunks, with a ground layer and a few pillars under a sun at 45 degrees,
/// rendered through <see cref="SceneRenderer"/> into an offscreen <see cref="Format.Rgba8Unorm"/> target from a fixed camera.
/// </summary>
public sealed class SyntheticScene : IDisposable
{
    /// <summary>
    /// The target width in pixels.
    /// </summary>
    public const int Width = 160;

    /// <summary>
    /// The target height in pixels.
    /// </summary>
    public const int Height = 96;

    /// <summary>
    /// The block the scene is built from, placed by edits.
    /// </summary>
    public static readonly ResourceLocation Stone = new("test", "stone");

    private const int TextureSize = 4;

    private static readonly TimeSpan _meshingTimeout = TimeSpan.FromSeconds(30);
    private static readonly ResourceLocation _ground = new("test", "ground");
    private static readonly ResourceLocation _grassTexture = new("test", "grass");
    private static readonly ResourceLocation _dirtTexture = new("test", "dirt");
    private static readonly ResourceLocation _stoneTexture = new("test", "stone");
    private static readonly (int X, int Z, int Height)[] _pillars = [(4, 6, 5), (12, 10, 3), (-6, 14, 7), (20, 4, 4), (2, 24, 9)];
    private static readonly Vector3 _cameraPosition = new(8.0f, 6.0f, -14.0f);
    private static readonly Vector3 _cameraTarget = new(8.0f, 3.5f, 0.0f);
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);

    private readonly IGpuDevice _device;
    private readonly GpuProbe _probe;
    private readonly ProbeTexture _target;
    private readonly PipelineLibrary _pipelines;
    private readonly RenderGraphExecutor _executor;
    private readonly GpuBlockAtlas _atlas;
    private readonly LightClusters _clusters;
    private readonly SceneRenderer _renderer;
    private readonly RenderContext _context;

    /// <summary>
    /// Builds the world and uploads the atlas on <paramref name="device"/>.
    /// </summary>
    public SyntheticScene(IGpuDevice device)
    {
        _device = device;
        _probe = new GpuProbe(device);
        var blocks = new BlockRegistry();
        blocks.Register(_ground, new BlockDefinition(_ground, "Ground", TextureTop: _grassTexture, TextureBottom: _dirtTexture, TextureSides: _dirtTexture));
        blocks.Register(Stone, new BlockDefinition(Stone, "Stone", TextureSides: _stoneTexture));
        var atlas = AtlasPacker.Pack(
        [
            new(_grassTexture, CreateTexture(86, 150, 62)),
            new(_dirtTexture, CreateTexture(134, 96, 67)),
            new(_stoneTexture, CreateTexture(128, 128, 128))
        ]);
        World = CreateWorld(blocks);
        Chunks = new GpuChunkMeshStore(device, new ChunkMeshManager(World, new BlockAtlas(atlas, blocks).ResolveUvs, NullLogger<ChunkMeshManager>.Instance));
        _pipelines = new PipelineLibrary(device, new ShaderLibrary(Path.Combine(AppContext.BaseDirectory, "Shaders"), device.Backend));
        _clusters = new LightClusters(device, _pipelines);
        _renderer = new SceneRenderer(device, _pipelines, Chunks, _clusters);
        _executor = new RenderGraphExecutor(device);
        _target = _probe.CreateTexture(new TextureDesc(Width, Height, 1, Format.Rgba8Unorm, TextureUsage.RenderTarget | TextureUsage.CopySource));
        _context = CreateContext();

        var commands = device.BeginFrame();
        _atlas = GpuBlockAtlas.Upload(commands, device, atlas);
        device.EndFrame(commands);
    }

    /// <summary>
    /// The scene's world.
    /// </summary>
    public World World { get; }

    /// <summary>
    /// The scene's chunk meshes on the GPU.
    /// </summary>
    public GpuChunkMeshStore Chunks { get; }

    /// <summary>
    /// Renders one frame and reads back the display-referred texels in row-major order.
    /// </summary>
    public Vector4[] RenderFrame()
    {
        var commands = _device.BeginFrame();
        var graph = new RenderGraph();
        var output = graph.ImportTexture("Output", _target.Handle, _target.Desc, _undefined, _copySource);
        _renderer.AddPasses(graph, new SceneFrame(_context, _atlas.Materials, [.. World.GetLoadedChunks()]), output, Format.Rgba8Unorm);
        _executor.Execute(graph, commands);
        _device.EndFrame(commands);
        _ = _target.TransitionTo(TextureState.CopySource);
        return _probe.ReadTexture(_target, new TextureRegion(0, 0, 0, Width, Height));
    }

    /// <summary>
    /// Renders frames until every chunk is meshed and uploaded, and returns the first frame that draws them all.
    /// </summary>
    public Vector4[] RenderUntilMeshed()
    {
        var clock = Stopwatch.StartNew();
        var settled = false;
        while (clock.Elapsed < _meshingTimeout)
        {
            var frame = RenderFrame();
            var idle = Chunks.PendingMeshes == 0 && World.GetLoadedChunks().All(chunk => !chunk.IsDirty);
            if (idle && settled)
            {
                return frame;
            }

            settled = idle;
            Thread.Sleep(1);
        }

        throw new TimeoutException($"The scene's chunks were not meshed within {_meshingTimeout}.");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _device.WaitIdle();
        _executor.Dispose();
        Chunks.Dispose();
        _clusters.Dispose();
        _pipelines.Dispose();
        _atlas.Release();
        _device.Release(_target.Handle);
        foreach (var chunk in World.GetLoadedChunks())
        {
            chunk.Dispose();
        }
    }

    private static World CreateWorld(BlockRegistry blocks)
    {
        var world = new World(Substitute.For<IWorldGenerator>(), 0, blocks);
        for (var x = -1; x <= 1; x++)
        {
            for (var z = -1; z <= 1; z++)
            {
                world.GetOrCreateChunk(new Vector2<int>(x, z));
            }
        }

        for (var x = -Chunk.Size; x < 2 * Chunk.Size; x++)
        {
            for (var z = -Chunk.Size; z < 2 * Chunk.Size; z++)
            {
                world.SetBlock(x, 0, z, _ground);
            }
        }

        foreach (var (x, z, height) in _pillars)
        {
            for (var y = 1; y <= height; y++)
            {
                world.SetBlock(x, y, z, Stone);
            }
        }

        return world;
    }

    private static TextureData CreateTexture(byte red, byte green, byte blue)
    {
        var pixels = new byte[TextureSize * TextureSize * 4];
        for (var texel = 0; texel < TextureSize * TextureSize; texel++)
        {
            var shade = (byte)(texel % 2 == 0 ? 0 : 16);
            pixels[texel * 4] = (byte)(red - shade);
            pixels[(texel * 4) + 1] = (byte)(green - shade);
            pixels[(texel * 4) + 2] = (byte)(blue - shade);
            pixels[(texel * 4) + 3] = 255;
        }

        return new TextureData(TextureSize, TextureSize, pixels);
    }

    private static RenderContext CreateContext()
    {
        var elevation = float.DegreesToRadians(45.0f);
        var azimuth = float.DegreesToRadians(30.0f);
        var toSun = new Vector3(MathF.Cos(elevation) * MathF.Cos(azimuth), MathF.Sin(elevation), MathF.Cos(elevation) * MathF.Sin(azimuth));

        return RenderContextBuilder.Build(
            view: Matrix4x4.CreateLookAt(_cameraPosition, _cameraTarget, Vector3.UnitY),
            projection: ReversedZ.InfinitePerspective(float.DegreesToRadians(70.0f), (float)Width / Height, 0.1f),
            cameraPosition: _cameraPosition,
            fogColor: Vector3.One,
            viewDistance: 48.0f,
            screenWidth: Width,
            screenHeight: Height,
            sun: new DirectionalLightData(-toSun, Vector3.One, DaylightModel.DirectNormalIlluminance(elevation)),
            pointLights: [],
            isUnderwater: false,
            time: 0.0f,
            settings: new GraphicsSettings(),
            atmosphereRayleigh: 1.0f,
            atmosphereMie: 1.0f,
            atmosphereOzone: 1.0f,
            atmosphereMieG: 0.8f);
    }
}
