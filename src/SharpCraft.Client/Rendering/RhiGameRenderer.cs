using ImGuiNET;
using Microsoft.Extensions.Logging;
using SharpCraft.Client.Gameplay;
using SharpCraft.Client.Input;
using SharpCraft.Client.Integrations.Steam;
using SharpCraft.Client.UI;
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
using SharpCraft.Sdk;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.UI;
using SharpCraft.Sdk.Universe;
using Silk.NET.Maths;
using System.Numerics;
#if DEBUG
using SharpCraft.Client.Shaders;
#endif

namespace SharpCraft.Client.Rendering;

/// <summary>
/// The game renderer on the RHI. It draws the lit scene through the render graph and every HUD through ImGui on top.
/// </summary>
/// <param name="session">The window, world, SDK and mods.</param>
/// <param name="device">The device created on the session's window, owned and disposed by the renderer.</param>
public sealed class RhiGameRenderer(GameSession session, IGpuDevice device) : IDisposable
{
    private readonly RhiGuiTextureStore _textures = new(device);
    private readonly SwapchainImageStates _imageStates = new();
    private readonly GameRenderContextBuilder _contextBuilder = new(session.World, session.Sdk);
    private readonly PostProcessSettings _postProcessSettings = new();
    private ISwapchain? _swapchain;
    private ImGuiRenderer? _imGui;
    private nint _imGuiContext;
    private ImGuiInputBridge? _input;
    private HudManager? _huds;
    private Hotbar? _hotbar;
    private AvatarLoader? _avatarLoader;
    private PipelineLibrary? _pipelines;
    private ChunkMeshManager? _meshManager;
    private GpuChunkMeshStore? _chunks;
    private SkyVisibilityClipmap? _skyVisibility;
    private HiZBuffer? _hiZ;
    private LightClusters? _clusters;
    private EnvironmentLighting? _environment;
    private ShadowMap? _shadowMap;
    private TemporalHistory? _history;
    private HistogramExposure? _exposure;
    private GpuStaticMesh? _torch;
    private IReadOnlyList<GpuStaticMesh> _staticMeshes = [];
    private SceneRenderer? _scene;
    private RenderGraphExecutor? _executor;
    private RhiBlockContent? _content;
#if DEBUG
    private ShaderHotReloader? _hotReloader;
#endif
    private bool _disposed;

    /// <summary>
    /// Gets the number of chunks waiting for a mesh build or upload.
    /// </summary>
    public int PendingChunkMeshes => _chunks?.PendingMeshes ?? 0;

    /// <summary>
    /// Creates every GPU resource and registers the renderer-owned HUDs.
    /// </summary>
    public void Load(GameRendererSetup setup)
    {
        var window = session.Window;
        var sdk = session.Sdk;

        var swapchain = device.CreateSwapchain(new SwapchainDesc(ToExtent(window.FramebufferSize), sdk.GraphicsSettings.VSync));
        _swapchain = swapchain;

        var shaders = new ShaderLibrary(Path.Combine(AppContext.BaseDirectory, "Shaders"), device.Backend);
        _imGuiContext = ImGui.CreateContext();
        ImGui.SetCurrentContext(_imGuiContext);
        ImGui.GetIO().Fonts.AddFontDefault();
        _imGui = new ImGuiRenderer(device, new ImGuiRendererSetup(shaders, swapchain.Format));
        _input = new ImGuiInputBridge(setup.Input);

        _huds = setup.Huds;
        _hotbar = setup.Hotbar;

        _avatarLoader = new AvatarLoader(_textures, sdk.LoggerFactory.CreateLogger<AvatarLoader>());
        _avatarLoader.BeginLoadSteamAvatar();

        var materials = LoadMaterials() ?? throw new InvalidOperationException("The RHI renderer needs at least one registered block material.");
        UploadContent(materials, setup.Hotbar);
        RecordUploadFrame(commands =>
        {
            var (torchWidth, torchHeight, torchPixels) = TorchModel.BuildTexture();
            var torchMesh = new StaticMeshData("Torch vertices", TorchModel.BuildMesh(), new RgbaImage(torchWidth, torchHeight, torchPixels));
            var torch = new StaticMeshUploader(device).Upload(commands, torchMesh);
            _torch = torch;
            _staticMeshes = [torch];
        });

        var pipelines = new PipelineLibrary(device, shaders);
        _pipelines = pipelines;
        var meshManager = new ChunkMeshManager(session.World, ResolveUvs, session.Jobs, sdk.LoggerFactory.CreateLogger<ChunkMeshManager>());
        _meshManager = meshManager;
        var chunks = new GpuChunkMeshStore(device, meshManager);
        _chunks = chunks;
        var skyVisibility = new SkyVisibilityClipmap(device, new ChunkOccupancyStore(session.Jobs, sdk.LoggerFactory.CreateLogger<ChunkOccupancyStore>()));
        _skyVisibility = skyVisibility;
        var hiZ = new HiZBuffer(device);
        _hiZ = hiZ;
        var clusters = new LightClusters(device, pipelines);
        _clusters = clusters;
        var environment = new EnvironmentLighting(device, pipelines);
        _environment = environment;
        var shadowMap = new ShadowMap(device);
        _shadowMap = shadowMap;
        var history = new TemporalHistory(device);
        _history = history;
        var exposure = new HistogramExposure(device, pipelines);
        _exposure = exposure;
        _scene = new SceneRenderer(device, pipelines, chunks, clusters, environment, shadowMap, history, exposure, skyVisibility, hiZ);
        var executor = new RenderGraphExecutor(device);
        _executor = executor;
        sdk.Huds.RegisterHud(new GpuTimingsHud(() => executor.LastTimings));

#if DEBUG
        var hotReloader = new ShaderHotReloader(pipelines, device.Backend, ShaderSourceRoot.Read(), sdk.LoggerFactory.CreateLogger<ShaderHotReloader>());
        _hotReloader = hotReloader;
        hotReloader.Start();
#endif
    }

    /// <summary>
    /// Draws one frame, HUDs last.
    /// </summary>
    public void Render(GameFrame frame)
    {
        var window = session.Window;
        var framebuffer = window.FramebufferSize;
        if (_swapchain is null
            || _imGui is null
            || _huds is null
            || _avatarLoader is null
            || _pipelines is null
            || _scene is null
            || _executor is null
            || _content is null
            || _exposure is null
            || framebuffer.X <= 0
            || framebuffer.Y <= 0)
        {
            return;
        }

        _swapchain.VSync = session.Sdk.GraphicsSettings.VSync;
        _pipelines.ApplyPendingReplacements();

        var commands = device.BeginFrame();
        _textures.Commands = commands;
        _avatarLoader.ProcessPending();
        _imGui.PrepareFrame(commands);

        var image = _swapchain.AcquireNextImage();
        var size = _swapchain.Size;
        var graph = new RenderGraph();
        var output = graph.ImportTexture(
            "Swapchain",
            image,
            new TextureDesc(size.Width, size.Height, 1, _swapchain.Format, TextureUsage.RenderTarget),
            _imageStates.ResolveInitialState(image),
            SwapchainImageStates.Presented);

        IChunk[] loadedChunks = [.. session.World.GetLoadedChunks()];
        var context = _contextBuilder.Build(frame, framebuffer, _exposure.ReadCompletedExposure()) with
        {
            Atmosphere = _postProcessSettings.Atmosphere
        };
        var sceneFrame = new SceneFrame(context, _content.Textures.Materials, loadedChunks, _staticMeshes, (float)frame.DeltaTime, _postProcessSettings);
        _scene.AddPasses(graph, sceneFrame, output, _swapchain.Format);

        ImGuiInputBridge.PrepareFrame(window, (float)frame.DeltaTime);
        ImGui.NewFrame();
        _huds.Draw(frame.DeltaTime, frame.Hud with
        {
            MeshManager = _meshManager,
            PostProcessing = _postProcessSettings,
            Avatar = _avatarLoader
        });
        ImGui.Render();
        var imGui = _imGui;
        var drawData = ImGui.GetDrawData();
        graph.AddPass("ImGui", pass => pass.WriteColor(output, LoadOp.Load), passContext => imGui.Render(passContext.Commands, drawData));

        _executor.Execute(graph, commands);

        _textures.Commands = null;
        device.EndFrame(commands);
        _swapchain.Present();
    }

    /// <summary>
    /// Adapts to a new framebuffer size in pixels.
    /// </summary>
    public void Resize(Vector2D<int> size)
    {
        _swapchain?.Resize(ToExtent(size));
    }

    /// <summary>
    /// Adds a torch model whose base sits at <paramref name="basePosition"/>.
    /// </summary>
    public void PlaceTorch(Vector3 basePosition)
    {
        _torch?.Place(basePosition);
    }

    /// <summary>
    /// Rebuilds the GPU resources derived from mod content after the mods re-register.
    /// </summary>
    public void ReloadContent()
    {
        if (_hotbar is { } hotbar && LoadMaterials() is { } materials)
        {
            UploadContent(materials, hotbar);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

#if DEBUG
        _hotReloader?.Dispose();
#endif
        device.WaitIdle();

        _executor?.Dispose();
        _chunks?.Dispose();
        _skyVisibility?.Dispose();
        _hiZ?.Dispose();
        _clusters?.Dispose();
        _environment?.Dispose();
        _shadowMap?.Dispose();
        _history?.Dispose();
        _exposure?.Dispose();
        _torch?.Release();
        _torch = null;
        _staticMeshes = [];
        if (_content is { } content)
        {
            ReleaseContent(content);
            _content = null;
        }

        _pipelines?.Dispose();
        _avatarLoader?.Dispose();
        _imGui?.Dispose();
        _input?.Dispose();
        if (_imGuiContext != nint.Zero)
        {
            ImGui.DestroyContext(_imGuiContext);
            _imGuiContext = nint.Zero;
        }

        _swapchain?.Dispose();
        device.Dispose();

        _disposed = true;
    }

    private List<KeyValuePair<ResourceLocation, BlockMaterialImages>>? LoadMaterials()
    {
        var materials = session.Sdk.Materials.All
            .Select(material => KeyValuePair.Create(material.Key, BlockMaterialLoader.Load(material.Value)))
            .ToList();

        return materials.Count == 0 ? null : materials;
    }

    private void RecordUploadFrame(Action<ICommandList> record)
    {
        var commands = device.BeginFrame();
        _textures.Commands = commands;
        record(commands);
        _textures.Commands = null;
        device.EndFrame(commands);
    }

    private void UploadContent(List<KeyValuePair<ResourceLocation, BlockMaterialImages>> materials, Hotbar hotbar)
    {
        var sdk = session.Sdk;
        var arrays = BlockTextureArrayBuilder.Build(materials);
        var textures = GpuBlockTextures.Upload(device, arrays);
        Dictionary<ResourceLocation, GuiTextureId> icons = [];
        RecordUploadFrame(_ =>
        {
            foreach (var (location, images) in materials)
            {
                icons.Add(location, _textures.Upload(new RgbaImage(images.Size, images.Size, images.Albedo)));
            }
        });

        if (_content is { } previous)
        {
            ReleaseContent(previous);
        }

        _content = new RhiBlockContent(new BlockTextureLayers(arrays.Layers, sdk.Blocks), textures, icons);
        sdk.Huds.RegisterHud(new HotbarHud(hotbar, icons, sdk.Blocks));
    }

    private void ReleaseContent(RhiBlockContent content)
    {
        content.Textures.Release();
        foreach (var icon in content.Icons.Values)
        {
            _textures.Release(icon);
        }
    }

    private void ResolveUvs(ushort blockId, Direction direction, Span<float> uvs)
    {
        var content = _content ?? throw new InvalidOperationException("Chunks mesh only after the block content is uploaded.");
        content.Layers.ResolveUvs(blockId, direction, uvs);
    }

    private static Extent2D ToExtent(Vector2D<int> size) => new(size.X, size.Y);
}
