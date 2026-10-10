using Microsoft.Extensions.Logging;
using SharpCraft.Client;
using SharpCraft.Client.Rendering;
using SharpCraft.Engine;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Commands;
using SharpCraft.Engine.Lifecycle;
using SharpCraft.Engine.Messaging;
using SharpCraft.Engine.Rendering.Lighting;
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
const int seed = 42;
var world = new World(generator, seed, blocks);
await world.GenerateAsync(32, Vector3.Zero);
ProgramLog.WorldGenerationComplete(logger);

if (rendererChoice is not RendererChoice.LegacyGl)
{
    ProgramLog.RhiRendererUnavailable(logger, rendererChoice);
    SteamClient.Shutdown();
    return;
}

// Window & Game Initialization
var contextFlags = ContextFlags.ForwardCompatible;
#if DEBUG
contextFlags |= ContextFlags.Debug;
#endif

var opts = WindowOptions.Default with
{
    API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, contextFlags, new APIVersion(4, 6)),
    Size = new Vector2D<int>(1920, 1080),
    Title = "SharpCraft",
    VSync = false,
    UpdatesPerSecond = 0.0,
    FramesPerSecond = 0.0
};

ProgramLog.CreatingWindow(logger);
using var window = Window.Create(opts);
var session = new GameSession(window, world, sdk, modLoader);
using var game = new Game(session, new LegacyGlGameRenderer(session));

// Game Loop
ProgramLog.EnteringGameLoop(logger);
game.Run();

// Cleanup
ProgramLog.ShuttingDown(logger);
SteamClient.Shutdown();
ProgramLog.ShutdownComplete(logger);