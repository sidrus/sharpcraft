using Microsoft.Extensions.Logging;
using SharpCraft.Client;
using SharpCraft.Client.Rendering;
using SharpCraft.Engine;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Commands;
using SharpCraft.Engine.Jobs;
using SharpCraft.Engine.Lifecycle;
using SharpCraft.Engine.Messaging;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Engine.Rhi.D3D12;
using SharpCraft.Engine.Rhi.Vulkan;
using SharpCraft.Engine.UI;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Blocks;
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
Environment.ExitCode = 1;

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

int? smokeFrames;
try
{
    smokeFrames = SmokeArguments.Parse(args);
}
catch (ArgumentException e)
{
    ProgramLog.InvalidSmokeArgument(logger, e);
    return;
}

// SDK Initialization
var materials = new Registry<BlockMaterial>();
var blocks = new BlockRegistry();
var channels = new ChannelManager(loggerFactory);
var commands = new CommandRegistry(loggerFactory.CreateLogger<CommandRegistry>());
var worldGen = new Registry<IWorldGenerator>();
const int MaxWorldChangesPerStep = 1024;
var worldCommands = new WorldCommandQueue(blocks, MaxWorldChangesPerStep);
var huds = new HudRegistry();
var lighting = new LightingSystem();
var graphicsSettings = new GraphicsSettings();
var sdk = new SharpCraftSdk
{
    Materials = materials,
    Blocks = blocks,
    Channels = channels,
    Commands = commands,
    World = worldGen,
    WorldCommands = worldCommands,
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

var modLoader = new ModLoader(loggerFactory.CreateLogger<ModLoader>(), modId => new ModSdk(modId, sdk, worldCommands, huds));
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

const int CoresReservedForRenderAndPool = 2;
using var jobs = new JobScheduler(Math.Max(1, Environment.ProcessorCount - CoresReservedForRenderAndPool));

// World Generation
ProgramLog.GeneratingWorld(logger);
var world = new World(generator, scene?.Seed ?? 42, blocks, jobs);
world.BlockChanged += new BlockEventPublisher(blocks, channels).PublishTransition;
await world.GenerateAsync(32, scene?.Position ?? Vector3.Zero);
ProgramLog.WorldGenerationComplete(logger);

// Window & Game Initialization
var rendererRequest = ToRendererRequest(rendererChoice);
var platform = OperatingSystem.IsWindows() ? OSPlatform.Windows : OSPlatform.Linux;
var candidates = RendererSelection.Resolve(rendererRequest, platform);
if (candidates.Count == 0)
{
    ProgramLog.RendererUnsupportedOnPlatform(logger, rendererRequest, platform);
    SteamClient.Shutdown();
    return;
}

var windowOptions = WindowOptions.Default with
{
    Size = new Vector2D<int>(1920, 1080),
    Title = "SharpCraft",
    VSync = false,
    UpdatesPerSecond = 0.0,
    FramesPerSecond = 0.0,
    API = candidates.Contains(GpuBackend.Vulkan) ? GraphicsAPI.DefaultVulkan : GraphicsAPI.None,
    IsVisible = smokeFrames is null
};

ProgramLog.CreatingWindow(logger);
var window = Window.Create(windowOptions);
window.Initialize();
if (CreateRhiDevice(rendererRequest, candidates, new SilkPresentationSurface(window)) is not { } device)
{
    window.Dispose();
    SteamClient.Shutdown();
    return;
}

var session = new GameSession(window, world, worldCommands, sdk, modLoader, jobs);
int renderedFrames;
using (var game = new Game(session, new RhiGameRenderer(session, device), scene, smokeFrames))
{
    ProgramLog.EnteringGameLoop(logger);
    try
    {
        game.Run();
    }
    catch (Exception e)
    {
        ProgramLog.GameLoopFailed(logger, e);
        throw;
    }

    renderedFrames = game.RenderedFrames;
}

window.Dispose();

ProgramLog.ShuttingDown(logger);
SteamClient.Shutdown();

var validationErrors = device.Diagnostics.ValidationErrorCount;
if (smokeFrames is { } expectedFrames)
{
    if (renderedFrames != expectedFrames || validationErrors > 0)
    {
        ProgramLog.SmokeRunFailed(logger, renderedFrames, expectedFrames, validationErrors);
        return;
    }

    ProgramLog.SmokeRunPassed(logger, renderedFrames);
}

Environment.ExitCode = 0;
ProgramLog.ShutdownComplete(logger);

static RendererRequest ToRendererRequest(RendererChoice choice) => choice switch
{
    RendererChoice.Auto => RendererRequest.Auto,
    RendererChoice.D3D12 => RendererRequest.D3D12,
    RendererChoice.Vulkan => RendererRequest.Vulkan,
    _ => throw new ArgumentOutOfRangeException(nameof(choice), choice, null)
};

IGpuDevice? CreateRhiDevice(RendererRequest request, IReadOnlyList<GpuBackend> candidates, IPresentationSurface surface)
{
    var enableValidation = false;
#if DEBUG
    enableValidation = true;
#endif
    var options = new GpuDeviceOptions(GpuAdapterKind.Hardware, enableValidation, surface);

    foreach (var backend in candidates)
    {
        try
        {
            ProgramLog.CreatingGpuDevice(logger, backend);
            return CreateGpuDevice(backend, options);
        }
        catch (GpuDeviceUnavailableException e)
        {
            ProgramLog.GpuDeviceUnavailable(logger, backend, e.Reason, string.Join(", ", e.MissingCapabilities), e);
        }
    }

    ProgramLog.NoGpuDeviceAvailable(logger, request, string.Join(", ", candidates));
    return null;
}

IGpuDevice CreateGpuDevice(GpuBackend backend, GpuDeviceOptions options) => backend switch
{
    GpuBackend.D3D12 => D3D12Device.Create(options, loggerFactory),
    GpuBackend.Vulkan => VulkanDevice.Create(options, loggerFactory),
    _ => throw new ArgumentOutOfRangeException(nameof(backend), backend, null)
};