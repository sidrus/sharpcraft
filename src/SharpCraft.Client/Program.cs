using Microsoft.Extensions.Logging;
using SharpCraft.Client;
using SharpCraft.Client.Rendering;
using SharpCraft.Engine;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Commands;
using SharpCraft.Engine.Lifecycle;
using SharpCraft.Engine.Messaging;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Engine.Rhi.D3D12;
using SharpCraft.Engine.Rhi.Vulkan;
using SharpCraft.Engine.UI;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.UI;
using SharpCraft.Sdk.Universe;
using Silk.NET.Maths;
using Silk.NET.Windowing;
using Steamworks;
using System.Numerics;
using System.Runtime.InteropServices;

// Setup Logging
using var loggerFactory = LoggerFactory.Create(builder =>
{
    builder
        .AddSimpleConsole(options =>
        {
            options.SingleLine = true;
            options.TimestampFormat = "HH:mm:ss ";
        })
        .SetMinimumLevel(LogLevel.Debug);
});

var logger = loggerFactory.CreateLogger<Program>();

RendererChoice rendererChoice;
try
{
    rendererChoice = RendererArguments.Parse(args);
}
catch (ArgumentException e)
{
    ProgramLog.InvalidRendererArgument(logger, e);
    return;
}

ScenePreset? scene;
try
{
    scene = SceneArguments.Parse(args);
}
catch (ArgumentException e)
{
    ProgramLog.InvalidSceneArgument(logger, e);
    return;
}

// SDK Initialization
var assets = new Registry<TextureData>();
var blocks = new BlockRegistry();
var channels = new ChannelManager(loggerFactory);
var commands = new CommandRegistry(loggerFactory.CreateLogger<CommandRegistry>());
var worldGen = new Registry<IWorldGenerator>();
var huds = new HudRegistry();
var lighting = new LightingSystem();
var graphicsSettings = new GraphicsSettings();
var sdk = new SharpCraftSdk
{
    Assets = assets,
    Blocks = blocks,
    Channels = channels,
    Commands = commands,
    World = worldGen,
    Huds = huds,
    Lighting = lighting,
    GraphicsSettings = graphicsSettings,
    LoggerFactory = loggerFactory,
};

ProgramLog.Starting(logger);
ProgramLog.ProcessArchitecture(logger, RuntimeInformation.ProcessArchitecture);
ProgramLog.RuntimeDirectory(logger, AppContext.BaseDirectory);

// Load and enable mods
ProgramLog.LoadingMods(logger);
var modsDirectory = Path.Combine(AppContext.BaseDirectory, "mods");

var modLoader = new ModLoader(loggerFactory.CreateLogger<ModLoader>(), sdk);
modLoader.LoadMods(modsDirectory);
if (modLoader.LoadedMods.All(m => m.Manifest.Id != "sharpcraft"))
{
    ProgramLog.NoModsFound(logger);
    return;
}

modLoader.EnableMods();

var defaultGeneratorId = new ResourceLocation("sharpcraft", "default");
if (!worldGen.TryGet(defaultGeneratorId, out var generator) || generator is null)
{
    ProgramLog.DefaultWorldGeneratorMissing(logger, defaultGeneratorId);
    return;
}

// Steam Integration
try
{
    ProgramLog.InitializingSteam(logger);
    SteamClient.Init(480);
    ProgramLog.SteamInitialized(logger, SteamClient.Name);
}
catch (Exception e)
{
    ProgramLog.SteamInitFailed(logger, e);
    return;
}

// World Generation
ProgramLog.GeneratingWorld(logger);
var world = new World(generator, scene?.Seed ?? 42, blocks);
await world.GenerateAsync(32, scene?.Position ?? Vector3.Zero);
ProgramLog.WorldGenerationComplete(logger);

// Window & Game Initialization
var windowOptions = WindowOptions.Default with
{
    Size = new Vector2D<int>(1920, 1080),
    Title = "SharpCraft",
    VSync = false,
    UpdatesPerSecond = 0.0,
    FramesPerSecond = 0.0
};

IGameRenderer renderer;
ProgramLog.CreatingWindow(logger);
using var window = rendererChoice is RendererChoice.LegacyGl
    ? CreateLegacyGlWindow()
    : Window.Create(windowOptions with { API = GraphicsAPI.None });
var session = new GameSession(window, world, sdk, modLoader);

if (rendererChoice is RendererChoice.LegacyGl)
{
    renderer = new LegacyGlGameRenderer(session);
}
else
{
    window.Initialize();
    if (CreateRhiDevice(ToRendererRequest(rendererChoice), new SilkPresentationSurface(window)) is not { } device)
    {
        SteamClient.Shutdown();
        return;
    }

    renderer = new RhiGameRenderer(session, device);
}

using var game = new Game(session, renderer, scene);

// Game Loop
ProgramLog.EnteringGameLoop(logger);
game.Run();

// Cleanup
ProgramLog.ShuttingDown(logger);
SteamClient.Shutdown();
ProgramLog.ShutdownComplete(logger);

IWindow CreateLegacyGlWindow()
{
    var contextFlags = ContextFlags.ForwardCompatible;
#if DEBUG
    contextFlags |= ContextFlags.Debug;
#endif

    return Window.Create(windowOptions with
    {
        API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, contextFlags, new APIVersion(4, 6))
    });
}

static RendererRequest ToRendererRequest(RendererChoice choice) => choice switch
{
    RendererChoice.D3D12 => RendererRequest.D3D12,
    RendererChoice.Vulkan => RendererRequest.Vulkan,
    _ => throw new ArgumentOutOfRangeException(nameof(choice), choice, null)
};

IGpuDevice? CreateRhiDevice(RendererRequest request, IPresentationSurface surface)
{
    var platform = OperatingSystem.IsWindows() ? OSPlatform.Windows : OSPlatform.Linux;
    if (RendererSelection.Resolve(request, platform) is not { } backend)
    {
        ProgramLog.RendererUnsupportedOnPlatform(logger, request, platform);
        return null;
    }

    var enableValidation = false;
#if DEBUG
    enableValidation = true;
#endif
    var options = new GpuDeviceOptions(GpuAdapterKind.Hardware, enableValidation, surface);

    try
    {
        ProgramLog.CreatingGpuDevice(logger, backend);
        return backend switch
        {
            GpuBackend.D3D12 => D3D12Device.Create(options, loggerFactory),
            GpuBackend.Vulkan => VulkanDevice.Create(options, loggerFactory),
            _ => throw new ArgumentOutOfRangeException(nameof(backend), backend, null)
        };
    }
    catch (GpuDeviceUnavailableException e)
    {
        ProgramLog.GpuDeviceUnavailable(logger, backend, e.Reason, string.Join(", ", e.MissingCapabilities), e);
        return null;
    }
}