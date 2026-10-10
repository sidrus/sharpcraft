using Microsoft.Extensions.Logging;
using SharpCraft.Client.Gameplay;
using SharpCraft.Client.Integrations.Steam;
using SharpCraft.Client.UI;
using SharpCraft.Engine.Rendering.Cameras;
using SharpCraft.Engine.Rendering.Chunks;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.PostProcessing;
using SharpCraft.Engine.Rendering.Renderers;
using SharpCraft.Engine.Rendering.Shaders;
using SharpCraft.Engine.Rendering.Textures;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.UI;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.OpenGL.Extensions.ImGui;
using Silk.NET.Windowing;
using System.Numerics;
using System.Runtime.InteropServices;
using GlslShaders = SharpCraft.Engine.Rendering.Shaders.Shaders;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// The OpenGL 4.6 game renderer built on <see cref="DefaultRenderPipeline"/>.
/// </summary>
public sealed partial class LegacyGlGameRenderer(GameSession session) : IGameRenderer
{
    private static readonly Vector3 _underwaterFog = new(0.0f, 0.4f, 0.8f);
    private static readonly Vector3 _skyFog = new(0.53f, 0.81f, 0.92f);

    private readonly ILogger<LegacyGlGameRenderer> _logger = session.Sdk.LoggerFactory.CreateLogger<LegacyGlGameRenderer>();
    private readonly LightingSystem _lighting = (LightingSystem)session.Sdk.Lighting;
    private GL? _gl;
    private ImGuiController? _imGui;
    private HudManager? _huds;
    private AvatarLoader? _avatarLoader;
    private TextureAtlas? _atlas;
    private ShaderProgram? _mainShader;
    private StaticMesh? _torch;
    private PostProcessingRenderer? _postProcessing;
    private DefaultRenderPipeline? _pipeline;
    private bool _disposed;

    /// <inheritdoc />
    public int PendingChunkMeshes => _pipeline is null
        ? 0
        : _pipeline.MeshManager.DirtyChunksCount + _pipeline.MeshManager.ProcessingChunksCount;

    /// <inheritdoc />
    public void Load(GameRendererSetup setup)
    {
        var window = session.Window;
        var sdk = session.Sdk;

        LogCreatingOpenglContext();
        var gl = window.CreateOpenGL();
        _gl = gl;
        LogOpenglContextCreated();

        gl.ClipControl(ClipControlOrigin.LowerLeft, ClipControlDepth.ZeroToOne);

#if DEBUG
        InitializeGlDebugOutput(gl);
#endif

        InitializeGraphicsState(gl);

        _huds = setup.Huds;
        _imGui = new ImGuiController(gl, window, setup.Input);

        _avatarLoader = new AvatarLoader(new GlGuiTextureStore(gl), sdk.LoggerFactory.CreateLogger<AvatarLoader>());
        _avatarLoader.BeginLoadSteamAvatar();

        var atlas = new TextureAtlas(gl, sdk.Assets);
        _atlas = atlas;
        atlas.Build();

        var blockAtlas = new BlockAtlas(atlas, sdk.Blocks);
        var meshManager = new ChunkMeshManager(session.World, blockAtlas.ResolveUvs, sdk.LoggerFactory.CreateLogger<ChunkMeshManager>());

        sdk.Huds.RegisterHud(new HotbarHud(setup.Hotbar, atlas, new GuiTextureId(atlas.DiffuseTextureId), sdk.Blocks));

        var cache = new ChunkRenderCache(gl);
        var mainShader = new ShaderProgram(gl, GlslShaders.DefaultVertex, GlslShaders.DefaultFragment);
        _mainShader = mainShader;
        var terrainRenderer = new TerrainRenderer(gl, cache, meshManager, atlas, mainShader);
        var waterRenderer = new WaterRenderer(gl, cache, meshManager, atlas);
        var staticMeshRenderer = new StaticMeshRenderer(gl);
        var (torchTexWidth, torchTexHeight, torchTexPixels) = TorchModel.BuildTexture();
        _torch = staticMeshRenderer.Register(TorchModel.BuildMesh(), torchTexWidth, torchTexHeight, torchTexPixels);
        var postProcessing = new PostProcessingRenderer(gl);
        _postProcessing = postProcessing;

        _pipeline = new DefaultRenderPipeline(gl, cache, meshManager, terrainRenderer, waterRenderer, staticMeshRenderer, postProcessing);
    }

    /// <inheritdoc />
    public void Render(GameFrame frame)
    {
        if (_gl is null || _pipeline is null || _imGui is null || _huds is null || _avatarLoader is null)
        {
            return;
        }

        ApplyVSync();

        var context = BuildRenderContext(frame);
        _gl.ClearColor(context.Fog.FogColor.X, context.Fog.FogColor.Y, context.Fog.FogColor.Z, 1.0f);

        _pipeline.Execute(session.World, context);
        _avatarLoader.ProcessPending();

        var deltaTime = (float)frame.DeltaTime;
        _imGui.Update(deltaTime);
        _huds.Draw(deltaTime, frame.Hud with
        {
            MeshManager = _pipeline.MeshManager,
            PostProcessing = _postProcessing,
            Avatar = _avatarLoader
        });
        _imGui.Render();
    }

    /// <inheritdoc />
    public void Resize(Vector2D<int> size)
    {
        _gl?.Viewport(0, 0, (uint)size.X, (uint)size.Y);
    }

    /// <inheritdoc />
    public void PlaceTorch(Vector3 basePosition)
    {
        _torch?.Place(basePosition);
    }

    /// <inheritdoc />
    public void ReloadContent()
    {
        _atlas?.Build();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (session.Window.GLContext is not null)
        {
            try
            {
                session.Window.MakeCurrent();
            }
            catch (Exception e)
            {
                LogMakeCurrentFailed(e);
            }
        }

        _pipeline?.Dispose();
        _mainShader?.Dispose();
        _atlas?.Dispose();
        _avatarLoader?.Dispose();
        _imGui?.Dispose();
        _gl?.Dispose();

        _disposed = true;
    }

    private void ApplyVSync()
    {
        var window = session.Window;
        var vSync = session.Sdk.GraphicsSettings.VSync;

        window.VSync = vSync;
        if (!vSync)
        {
            window.FramesPerSecond = 0;
            window.UpdatesPerSecond = 0;
        }
    }

    private RenderContext BuildRenderContext(GameFrame frame)
    {
        var window = session.Window;
        var world = session.World;
        var camera = frame.Camera;
        var alpha = frame.InterpolationAlpha;

        var cameraPosition = (camera as FirstPersonCamera)?.GetInterpolatedPosition(alpha) ?? camera.Position;
        var block = world.GetBlock((int)Math.Floor(cameraPosition.X), (int)Math.Floor(cameraPosition.Y), (int)Math.Floor(cameraPosition.Z));
        var isUnderwater = block.IsFluid;

        var sunElevation = Sun.ElevationOf(_lighting.Sun.Direction);
        var fogColor = (isUnderwater ? _underwaterFog : _skyFog) * Photometry.LambertianLuminance(
            DaylightModel.HorizontalIlluminance(sunElevation),
            cosIncidence: 1.0f,
            albedo: 1.0f);

        return RenderContextBuilder.Build(
            view: camera.GetViewMatrix(alpha),
            projection: camera.GetProjectionMatrix((float)window.Size.X / window.Size.Y),
            cameraPosition: cameraPosition,
            fogColor: fogColor,
            viewDistance: world.Size * World.ChunkSize,
            screenWidth: window.Size.X,
            screenHeight: window.Size.Y,
            sun: new DirectionalLightData(_lighting.Sun.Direction, _lighting.Sun.Color, _lighting.Sun.IlluminanceLux),
            pointLights: _lighting.GetActivePointLights().ToArray(),
            isUnderwater: isUnderwater,
            time: _lighting.WorldTime?.Time ?? 0f,
            settings: session.Sdk.GraphicsSettings,
            atmosphereRayleigh: _postProcessing?.RayleighScale ?? 1.0f,
            atmosphereMie: _postProcessing?.MieScale ?? 1.0f,
            atmosphereOzone: _postProcessing?.OzoneScale ?? 1.0f,
            atmosphereMieG: _postProcessing?.ScatteringG ?? 0.8f);
    }

    private static void InitializeGraphicsState(GL gl)
    {
        gl.Enable(EnableCap.DepthTest);
        gl.Enable(EnableCap.CullFace);
        gl.ClearColor(0.53f, 0.81f, 0.92f, 1.0f);
        gl.ClearDepth(0.0f);
        gl.DepthFunc(DepthFunction.Greater);
    }

#if DEBUG
    private DebugProc? _glDebugProc;

    private unsafe void InitializeGlDebugOutput(GL gl)
    {
        gl.Enable(EnableCap.DebugOutput);
        gl.Enable(EnableCap.DebugOutputSynchronous);
        _glDebugProc = OnGlDebugMessage;
        gl.DebugMessageCallback(_glDebugProc, null);
    }

    private void OnGlDebugMessage(GLEnum source, GLEnum type, int id, GLEnum severity, int length, nint message, nint userParam)
    {
        if (severity == GLEnum.DebugSeverityNotification)
        {
            return;
        }

        var text = length > 0
            ? Marshal.PtrToStringAnsi(message, length)
            : Marshal.PtrToStringAnsi(message);

        if (type == GLEnum.DebugTypePerformance)
        {
            LogGlInfo(source, type, id, text);
            return;
        }

        switch (severity)
        {
            case GLEnum.DebugSeverityHigh:
                LogGlError(source, type, id, text);
                break;
            case GLEnum.DebugSeverityMedium:
                LogGlWarning(source, type, id, text);
                break;
            default:
                LogGlInfo(source, type, id, text);
                break;
        }
    }
#endif
}
