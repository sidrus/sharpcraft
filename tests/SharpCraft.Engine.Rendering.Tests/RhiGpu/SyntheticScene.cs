using System.Diagnostics;
using System.Numerics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SharpCraft.Sdk.Jobs;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Jobs;
using SharpCraft.Engine.Rendering.Chunks;
using SharpCraft.Engine.Rendering.Exposure;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.IBL;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Meshes;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.ScreenSpace;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rendering.SkyVisibility;
using SharpCraft.Engine.Rendering.Temporal;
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
/// A fixed block world of three by three chunks, with a ground layer and a few pillars under a sun at a settable elevation,
/// rendered through <see cref="SceneRenderer"/> into an offscreen <see cref="Format.Rgba8Unorm"/> target from a fixed camera,
/// or built for one of the <see cref="SyntheticPreset"/> scenes.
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

    /// <summary>
    /// The transparent fluid block, placed by edits, which meshes into the water meshes.
    /// </summary>
    public static readonly ResourceLocation Water = new("test", "water");

    /// <summary>
    /// An unregistered block, which resolves to air, placed by edits that remove blocks.
    /// </summary>
    public static readonly ResourceLocation Air = new("test", "air");

    /// <summary>
    /// The stone shell of the <see cref="SyntheticPreset.Cave"/> scene, with walls on its X and Z faces and its roof at its maximum Y.
    /// </summary>
    public static readonly BlockBox CaveShell = new((2, 1, -4), (14, 6, 4));

    /// <summary>
    /// The seconds every frame advances the exposure adaptation by, the adaptation clock's 0.25-second ceiling.
    /// </summary>
    public const float FrameSeconds = 0.25f;

    private const int TextureSize = 4;
    private const byte MiddleGraySrgb = 118;
    private const float InstantAdaptationSpeed = 1000.0f;
    private const float ConvergedChange = 1.0f / 255.0f;
    private const float Noon = 12.0f;
    private const float Dawn = 5.5f;
    private const float Night = 22.0f;
    private const float SettledExposureStops = 0.25f;
    private const int SettledFrames = 3;
    private const string OccupancyUploadPass = "Occupancy upload";

    private static readonly TimeSpan _meshingTimeout = TimeSpan.FromSeconds(30);
    private static readonly ResourceLocation _ground = new("test", "ground");
    private static readonly ResourceLocation _groundTopMaterial = new("test", "ground_top");
    private static readonly ResourceLocation _dirtMaterial = new("test", "dirt");
    private static readonly ResourceLocation _stoneMaterial = new("test", "stone");
    private static readonly (int X, int Z, int Height)[] _pillars = [(4, 6, 5), (12, 10, 3), (-6, 14, 7), (20, 4, 4), (2, 24, 9)];
    private static readonly Vector3 _defaultCameraPosition = new(8.0f, 6.0f, -14.0f);
    private static readonly Matrix4x4 _defaultView = Matrix4x4.CreateLookAt(_defaultCameraPosition, new Vector3(8.0f, 3.5f, 0.0f), Vector3.UnitY);
    private static readonly Vector3 _caveCameraPosition = new(4.0f, 3.0f, 0.5f);
    private static readonly Vector3 _caveCameraTarget = new(13.0f, 2.0f, 0.5f);
    private static readonly PointLightData _caveTorch = new(new Vector3(8.5f, 1.55f, 0.5f), new Vector3(1.0f, 0.55f, 0.2f), 100.0f, 12.0f);
    private static readonly BlockBox _pool = new((-4, 1, -16), (20, 4, 12));
    private static readonly Vector3 _underwaterCameraPosition = new(8.0f, 3.0f, -12.0f);
    private static readonly Vector3 _underwaterCameraTarget = new(8.0f, 2.0f, 0.0f);
    private static readonly Matrix4x4 _projection = ReversedZ.InfinitePerspective(float.DegreesToRadians(70.0f), (float)Width / Height, 0.1f);
    private static readonly float _sunAzimuth = float.DegreesToRadians(30.0f);
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);
    private static readonly ShaderManifestEntry _captureVertex = new("graph_probe_vs", "GraphProbe.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _capturePixel = new("graph_probe_sample_ps", "GraphProbe.hlsl", "PSSample", ShaderStage.Pixel, []);

    private readonly IGpuDevice _device;
    private readonly GpuProbe _probe;
    private readonly ProbeTexture _target;
    private readonly ProbeTexture _sceneColor;
    private readonly PipelineHandle _capture;
    private readonly PipelineLibrary _pipelines;
    private readonly RenderGraphExecutor _executor;
    private readonly GpuBlockTextures _textures;
    private readonly LightClusters _clusters;
    private readonly EnvironmentLighting _environment;
    private readonly ShadowMap _shadowMap;
    private readonly TemporalHistory _history;
    private readonly HistogramExposure _exposure;
    private readonly JobScheduler _jobs = new(2);
    private readonly ChunkOccupancyStore _occupancyStore;
    private readonly SkyVisibilityClipmap _skyVisibility;
    private readonly HiZBuffer _hiZ;
    private readonly SceneRenderer _renderer;
    private readonly List<GpuStaticMesh> _staticMeshes = [];
    private Vector3 _cameraPosition = _defaultCameraPosition;
    private Matrix4x4 _view = _defaultView;
    private bool _settlesPreExposure;
    private float? _settledExposure;
    private int _framesSinceSettledChange;
    private bool _stagedOccupancy;

    /// <summary>
    /// Builds the world and uploads the block texture arrays on <paramref name="device"/>.
    /// </summary>
    public SyntheticScene(IGpuDevice device)
        : this(device, [])
    {
    }

    /// <summary>
    /// Builds the world and uploads the block texture arrays on <paramref name="device"/>, with one more solid block per entry of
    /// <paramref name="materialBlocks"/>, named by its location and showing its material on every face.
    /// </summary>
    public SyntheticScene(IGpuDevice device, IReadOnlyList<KeyValuePair<ResourceLocation, BlockMaterialImages>> materialBlocks)
    {
        _device = device;
        _probe = new GpuProbe(device);
        _occupancyStore = new ChunkOccupancyStore(_jobs, NullLogger<ChunkOccupancyStore>.Instance);
        var blocks = new BlockRegistry();
        blocks.Register(_ground, new BlockDefinition(_ground, "Ground", MaterialTop: _groundTopMaterial, MaterialBottom: _dirtMaterial, MaterialSides: _dirtMaterial));
        blocks.Register(Stone, new BlockDefinition(Stone, "Stone", MaterialSides: _stoneMaterial));
        blocks.Register(Water, new BlockDefinition(Water, "Water", BlockFlags.Transparent | BlockFlags.Fluid));
        foreach (var (location, _) in materialBlocks)
        {
            blocks.Register(location, new BlockDefinition(location, location.Path, MaterialSides: location));
        }

        var arrays = BlockTextureArrayBuilder.Build(
        [
            new(_groundTopMaterial, CreateMaterial((MiddleGraySrgb, MiddleGraySrgb, MiddleGraySrgb))),
            new(_dirtMaterial, CreateMaterial((134, 96, 67))),
            new(_stoneMaterial, CreateMaterial((128, 128, 128))),
            .. materialBlocks
        ]);
        World = CreateWorld(blocks);
        Chunks = new GpuChunkMeshStore(device, new ChunkMeshManager(World, new BlockTextureLayers(arrays.Layers, blocks).ResolveUvs, _jobs, NullLogger<ChunkMeshManager>.Instance));
        _pipelines = new PipelineLibrary(device, new ShaderLibrary(Path.Combine(AppContext.BaseDirectory, "Shaders"), device.Backend));
        _clusters = new LightClusters(device, _pipelines);
        _environment = new EnvironmentLighting(device, _pipelines);
        _shadowMap = new ShadowMap(device);
        _history = new TemporalHistory(device);
        _exposure = new HistogramExposure(device, _pipelines);
        _skyVisibility = new SkyVisibilityClipmap(device, _occupancyStore);
        _hiZ = new HiZBuffer(device);
        _renderer = new SceneRenderer(device, _pipelines, Chunks, _clusters, _environment, _shadowMap, _history, _exposure, _skyVisibility, _hiZ);
        _executor = new RenderGraphExecutor(device);
        _target = _probe.CreateTexture(new TextureDesc(Width, Height, 1, Format.Rgba8Unorm, TextureUsage.RenderTarget | TextureUsage.CopySource));
        _sceneColor = _probe.CreateTexture(new TextureDesc(Width, Height, 1, Format.Rgba32Float, TextureUsage.RenderTarget | TextureUsage.CopySource));
        _capture = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(_probe.CompileShader(_captureVertex), _probe.CompileShader(_capturePixel), [Format.Rgba32Float], CullMode.None, BlendMode.Opaque),
            _capturePixel.Name);

        _textures = GpuBlockTextures.Upload(device, arrays);
    }

    /// <summary>
    /// Builds the world for <paramref name="preset"/>, with the sun at the elevation the game's sun has at the preset's hour.
    /// </summary>
    public SyntheticScene(IGpuDevice device, SyntheticPreset preset)
        : this(device)
    {
        SunElevationDegrees = GameSun.CalculateElevationDegrees(preset switch
        {
            SyntheticPreset.Dawn => Dawn,
            SyntheticPreset.Night => Night,
            _ => Noon
        });
        if (preset == SyntheticPreset.Cave)
        {
            BuildCave();
        }
        else if (preset == SyntheticPreset.Underwater)
        {
            FillPool();
        }
    }

    /// <summary>
    /// The sun's elevation above the horizon in degrees that every later frame is built with, 45 by default.
    /// </summary>
    public float SunElevationDegrees { get; set; } = 45.0f;

    /// <summary>
    /// The illuminance of the scene's sun in lux, before pre-exposure.
    /// </summary>
    public float SunIlluminance => DaylightModel.DirectNormalIlluminance(float.DegreesToRadians(SunElevationDegrees));

    /// <summary>
    /// The unit direction from the scene toward the sun.
    /// </summary>
    public Vector3 ToSun
    {
        get
        {
            var elevation = float.DegreesToRadians(SunElevationDegrees);
            return new Vector3(MathF.Cos(elevation) * MathF.Cos(_sunAzimuth), MathF.Sin(elevation), MathF.Cos(elevation) * MathF.Sin(_sunAzimuth));
        }
    }

    /// <summary>
    /// Whether the camera stands in a fluid block, as the game decides it, which every frame's context reports.
    /// </summary>
    public bool IsUnderwater => World.GetBlock((int)MathF.Floor(_cameraPosition.X), (int)MathF.Floor(_cameraPosition.Y), (int)MathF.Floor(_cameraPosition.Z)).IsFluid;

    /// <summary>
    /// The scene's world.
    /// </summary>
    public World World { get; }

    /// <summary>
    /// The scene's chunk meshes on the GPU.
    /// </summary>
    public GpuChunkMeshStore Chunks { get; }

    /// <summary>
    /// The graphics settings every later frame is built with.
    /// </summary>
    public GraphicsSettings Settings { get; } = new();

    /// <summary>
    /// The volumetric and bloom values every later frame is built with.
    /// </summary>
    public PostProcessSettings PostProcessing { get; } = new();

    /// <summary>
    /// Whether every later frame is jittered and resolved by temporal antialiasing, as in the game.
    /// </summary>
    public bool UseTaa { get; set; } = true;

    /// <summary>
    /// Whether every later frame may draw bloom, as in the game.
    /// </summary>
    public bool UseBloom { get; set; } = true;

    /// <summary>
    /// The point lights every later frame culls and shades, before pre-exposure.
    /// </summary>
    public PointLightData[] PointLights { get; set; } = [];

    /// <summary>
    /// The adapted exposure every later frame is pre-exposed by in place of the one read back from the latest completed frame, or null to read it back.
    /// </summary>
    public float? AdaptedExposureOverride { get; set; }

    /// <summary>
    /// Turns off temporal antialiasing and the volumetrics, whose dither changes every frame, makes the exposure adapt fully
    /// within each frame, and settles the pre-exposure, so two frames of the same scene display the same image and shade with the
    /// same pre-exposure. A settled pre-exposure follows the read-back adapted exposure only once it differs by more than
    /// a quarter stop, and <see cref="RenderUntilMeshed"/> also waits for it to hold for three frames.
    /// </summary>
    public void MakeFramesRepeatable()
    {
        UseTaa = false;
        PostProcessing.VolumetricEnabled = false;
        Settings.AutoExposureSpeed = InstantAdaptationSpeed;
        _settlesPreExposure = true;
    }

    /// <summary>
    /// Uploads a static mesh in a frame of its own and draws it in every later frame. The scene releases it.
    /// </summary>
    /// <returns>The mesh, with no placements.</returns>
    public GpuStaticMesh AddStaticMesh(float[] vertices, RgbaImage texture)
    {
        var commands = _device.BeginFrame();
        var mesh = new StaticMeshUploader(_device).Upload(commands, new StaticMeshData("Test static mesh", vertices, texture));
        _device.EndFrame(commands);
        _staticMeshes.Add(mesh);
        return mesh;
    }

    /// <summary>
    /// Returns the pixel position, from the top-left corner of the target, that a world position projects to under the default
    /// camera, which every preset but <see cref="SyntheticPreset.Cave"/> and <see cref="SyntheticPreset.Underwater"/> keeps.
    /// </summary>
    public static Vector2 ProjectToPixel(Vector3 world)
    {
        var clip = Vector4.Transform(new Vector4(world, 1.0f), _defaultView * _projection);
        var ndc = new Vector2(clip.X, clip.Y) / clip.W;
        return new Vector2((ndc.X + 1.0f) * 0.5f * Width, (1.0f - ndc.Y) * 0.5f * Height);
    }

    /// <summary>
    /// Returns the world position where the default camera's ray through a texel's center meets the plane at height
    /// <paramref name="y"/>, or null where the ray does not descend to it.
    /// </summary>
    public static Vector3? FindGroundPosition(int texel, float y)
    {
        var ndc = new Vector2(
            (((texel % Width) + 0.5f) / Width * 2.0f) - 1.0f,
            1.0f - (((texel / Width) + 0.5f) / Height * 2.0f));
        _ = Matrix4x4.Invert(_defaultView, out var cameraToWorld);
        var ray = Vector3.TransformNormal(new Vector3(ndc.X / _projection.M11, ndc.Y / _projection.M22, -1.0f), cameraToWorld);
        return ray.Y < 0.0f ? _defaultCameraPosition + (ray * ((y - _defaultCameraPosition.Y) / ray.Y)) : null;
    }

    /// <summary>
    /// Renders one frame and reads back the display-referred texels in row-major order.
    /// </summary>
    public Vector4[] RenderFrame()
    {
        var commands = _device.BeginFrame();
        var graph = new RenderGraph();
        var output = graph.ImportTexture("Output", _target.Handle, _target.Desc, _undefined, _copySource);
        _renderer.AddPasses(graph, CreateFrame(), output, Format.Rgba8Unorm);
        RecordOccupancyStaging(graph);
        _executor.Execute(graph, commands);
        _device.EndFrame(commands);
        return ReadDisplay();
    }

    /// <summary>
    /// Renders one frame that also copies the scene color before the output transform, and reads both back.
    /// </summary>
    public SyntheticFrame CaptureFrame()
    {
        var commands = _device.BeginFrame();
        var graph = new RenderGraph();
        var output = graph.ImportTexture("Output", _target.Handle, _target.Desc, _undefined, _copySource);
        var sceneColor = graph.ImportTexture("Scene color capture", _sceneColor.Handle, _sceneColor.Desc, _undefined, _copySource);
        var frame = CreateFrame();
        var targets = _renderer.AddPasses(graph, frame, output, Format.Rgba8Unorm);
        var description = graph.Describe();
        var passNames = description.Passes.Select(pass => pass.Name).ToList();
        var sceneDesc = description.Textures[targets.Color.Index].Desc;
        RecordOccupancyStaging(graph);
        graph.AddPass(
            "Scene color capture",
            pass =>
            {
                pass.ReadTexture(targets.Color);
                pass.WriteColor(sceneColor, LoadOp.DontCare);
            },
            context =>
            {
                context.Commands.SetPipeline(_capture);
                context.Commands.PushConstants(new GraphProbeConstants(Vector4.Zero, context.ResolveBindless(targets.Color).Value, 0.0f));
                context.Commands.Draw(3, 1, 0, 0);
            });
        _executor.Execute(graph, commands);
        _device.EndFrame(commands);
        var display = ReadDisplay();
        _ = _sceneColor.TransitionTo(TextureState.CopySource);
        return new SyntheticFrame(display, _probe.ReadTexture(_sceneColor, new TextureRegion(0, 0, 0, Width, Height)), passNames, frame.Context.Lighting.PreExposure, new Extent2D(sceneDesc.Width, sceneDesc.Height));
    }

    /// <summary>
    /// Renders frames until every chunk is meshed and uploaded, every occupancy build is applied and uploaded, and any settled
    /// pre-exposure holds, and returns the first frame that draws them all.
    /// </summary>
    public Vector4[] RenderUntilMeshed()
    {
        var clock = Stopwatch.StartNew();
        var settled = false;
        while (clock.Elapsed < _meshingTimeout)
        {
            var frame = RenderFrame();
            var idle = Chunks.PendingMeshes == 0
                && World.GetLoadedChunks().All(chunk => !chunk.IsDirty)
                && _occupancyStore.PendingCount == 0
                && !_stagedOccupancy
                && HasSettledPreExposure();
            if (idle && settled)
            {
                return frame;
            }

            settled = idle;
            Thread.Sleep(1);
        }

        throw new TimeoutException($"The scene's chunks were not meshed within {_meshingTimeout}.");
    }

    /// <summary>
    /// Renders frames until every chunk is meshed and uploaded and the display then changes by at most 1/255 in every channel from
    /// one frame to the next, which is when the exposure has converged, and returns the last frame.
    /// </summary>
    public Vector4[] RenderUntilConverged()
    {
        var previous = RenderUntilMeshed();
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < _meshingTimeout)
        {
            var frame = RenderFrame();
            var largestChange = frame
                .Zip(previous, (current, last) => Vector4.Abs(current - last))
                .Max(change => MathF.Max(MathF.Max(change.X, change.Y), change.Z));
            if (largestChange <= ConvergedChange)
            {
                return frame;
            }

            previous = frame;
        }

        throw new TimeoutException($"The scene's exposure did not converge within {_meshingTimeout}.");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _jobs.Dispose();
        _device.WaitIdle();
        _executor.Dispose();
        Chunks.Dispose();
        _skyVisibility.Dispose();
        _hiZ.Dispose();
        _clusters.Dispose();
        _environment.Dispose();
        _shadowMap.Dispose();
        _history.Dispose();
        _exposure.Dispose();
        foreach (var mesh in _staticMeshes)
        {
            mesh.Release();
        }

        _device.Release(_capture);
        _pipelines.Dispose();
        _textures.Release();
        _device.Release(_target.Handle);
        _device.Release(_sceneColor.Handle);
        foreach (var chunk in World.GetLoadedChunks())
        {
            chunk.Dispose();
        }
    }

    private static World CreateWorld(BlockRegistry blocks)
    {
        var world = new World(Substitute.For<IWorldGenerator>(), 0, blocks, Substitute.For<IJobScheduler>());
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

    private static BlockMaterialImages CreateMaterial((byte Red, byte Green, byte Blue) color)
    {
        byte[] pixels = [.. Enumerable.Range(0, TextureSize * TextureSize).SelectMany(_ => new[] { color.Red, color.Green, color.Blue, (byte)255 })];
        return BlockMaterialImages.Create(new RgbaImage(TextureSize, TextureSize, pixels), null, null);
    }

    private static void VisitBlocks(BlockBox box, Action<int, int, int> visit)
    {
        for (var x = box.Min.X; x <= box.Max.X; x++)
        {
            for (var y = box.Min.Y; y <= box.Max.Y; y++)
            {
                for (var z = box.Min.Z; z <= box.Max.Z; z++)
                {
                    visit(x, y, z);
                }
            }
        }
    }

    private void BuildCave()
    {
        VisitBlocks(
            CaveShell,
            (x, y, z) =>
            {
                if (x == CaveShell.Min.X || x == CaveShell.Max.X || z == CaveShell.Min.Z || z == CaveShell.Max.Z || y == CaveShell.Max.Y)
                {
                    World.SetBlock(x, y, z, Stone);
                }
            });
        PointLights = [_caveTorch];
        MoveCamera(_caveCameraPosition, _caveCameraTarget);
    }

    private void FillPool()
    {
        VisitBlocks(
            _pool,
            (x, y, z) =>
            {
                if (!World.GetBlock(x, y, z).IsSolid)
                {
                    World.SetBlock(x, y, z, Water);
                }
            });
        MoveCamera(_underwaterCameraPosition, _underwaterCameraTarget);
    }

    private void MoveCamera(Vector3 position, Vector3 target)
    {
        _cameraPosition = position;
        _view = Matrix4x4.CreateLookAt(position, target, Vector3.UnitY);
    }

    private Vector4[] ReadDisplay()
    {
        _ = _target.TransitionTo(TextureState.CopySource);
        return _probe.ReadTexture(_target, new TextureRegion(0, 0, 0, Width, Height));
    }

    private void RecordOccupancyStaging(RenderGraph graph) =>
        _stagedOccupancy = graph.Describe().Passes.Any(pass => pass.Name == OccupancyUploadPass);

    private SceneFrame CreateFrame() => new(CreateContext(), _textures.Materials, [.. World.GetLoadedChunks()], _staticMeshes, FrameSeconds, PostProcessing);

    private bool HasSettledPreExposure() =>
        !_settlesPreExposure || AdaptedExposureOverride is not null || (_settledExposure is not null && _framesSinceSettledChange >= SettledFrames);

    private float? ReadAdaptedExposure()
    {
        var readBack = _exposure.ReadCompletedExposure();
        if (!_settlesPreExposure)
        {
            return readBack;
        }

        _framesSinceSettledChange++;
        if (readBack is { } exposure && (_settledExposure is not { } settled || MathF.Abs(MathF.Log2(exposure / settled)) > SettledExposureStops))
        {
            _settledExposure = exposure;
            _framesSinceSettledChange = 0;
        }

        return _settledExposure;
    }

    private RenderContext CreateContext()
    {
        var context = RenderContextBuilder.Build(
            view: _view,
            projection: _projection,
            cameraPosition: _cameraPosition,
            fogColor: Vector3.One,
            viewDistance: 48.0f,
            screenWidth: Width,
            screenHeight: Height,
            sun: new DirectionalLightData(-ToSun, Vector3.One, SunIlluminance),
            pointLights: PointLights,
            isUnderwater: IsUnderwater,
            time: 0.0f,
            settings: Settings,
            atmosphereRayleigh: 1.0f,
            atmosphereMie: 1.0f,
            atmosphereOzone: 1.0f,
            atmosphereMieG: 0.8f,
            adaptedExposure: AdaptedExposureOverride ?? ReadAdaptedExposure());
        return context with { Effects = context.Effects with { UseTaa = UseTaa, UseBloom = UseBloom } };
    }
}
