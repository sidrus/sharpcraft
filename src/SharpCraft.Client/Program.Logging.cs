using Microsoft.Extensions.Logging;
using SharpCraft.Engine.Rhi;
using SharpCraft.Sdk.Resources;
using System.Runtime.InteropServices;

namespace SharpCraft.Client;

internal static partial class ProgramLog
{
    [LoggerMessage(LogLevel.Information, "SharpCraft starting...")]
    public static partial void Starting(ILogger logger);

    [LoggerMessage(LogLevel.Information, "Process Architecture: {arch}")]
    public static partial void ProcessArchitecture(ILogger logger, Architecture arch);

    [LoggerMessage(LogLevel.Information, "Runtime Directory: {dir}")]
    public static partial void RuntimeDirectory(ILogger logger, string dir);

    [LoggerMessage(LogLevel.Information, "Loading mods...")]
    public static partial void LoadingMods(ILogger logger);

    [LoggerMessage(LogLevel.Critical, "No mods found. Ensure SharpCraft is installed correctly")]
    public static partial void NoModsFound(ILogger logger);

    [LoggerMessage(LogLevel.Critical, "Default world generator {generator} is not registered. Check the mod enable errors above")]
    public static partial void DefaultWorldGeneratorMissing(ILogger logger, ResourceLocation generator);

    [LoggerMessage(LogLevel.Debug, "Initializing Steam...")]
    public static partial void InitializingSteam(ILogger logger);

    [LoggerMessage(LogLevel.Information, "Steam initialized: {name}")]
    public static partial void SteamInitialized(ILogger logger, string name);

    [LoggerMessage(LogLevel.Error, "Could not initialize Steam. Ensure Steam is running")]
    public static partial void SteamInitFailed(ILogger logger, Exception ex);

    [LoggerMessage(LogLevel.Information, "Generating world...")]
    public static partial void GeneratingWorld(ILogger logger);

    [LoggerMessage(LogLevel.Information, "World generation complete")]
    public static partial void WorldGenerationComplete(ILogger logger);

    [LoggerMessage(LogLevel.Critical, "Invalid --renderer argument")]
    public static partial void InvalidRendererArgument(ILogger logger, Exception ex);

    [LoggerMessage(LogLevel.Critical, "Invalid --scene argument")]
    public static partial void InvalidSceneArgument(ILogger logger, Exception ex);

    [LoggerMessage(LogLevel.Critical, "Invalid --smoke-frames argument")]
    public static partial void InvalidSmokeArgument(ILogger logger, Exception ex);

    [LoggerMessage(LogLevel.Critical, "Smoke run failed after {renderedFrames} of {expectedFrames} frames with {validationErrors} GPU validation errors")]
    public static partial void SmokeRunFailed(ILogger logger, int renderedFrames, int expectedFrames, int validationErrors);

    [LoggerMessage(LogLevel.Information, "Smoke run passed with {renderedFrames} frames and no GPU validation errors")]
    public static partial void SmokeRunPassed(ILogger logger, int renderedFrames);

    [LoggerMessage(LogLevel.Critical, "The {request} renderer cannot run on {platform}")]
    public static partial void RendererUnsupportedOnPlatform(ILogger logger, RendererRequest request, OSPlatform platform);

    [LoggerMessage(LogLevel.Information, "Creating the {backend} device...")]
    public static partial void CreatingGpuDevice(ILogger logger, GpuBackend backend);

    [LoggerMessage(LogLevel.Warning, "The {backend} device is unavailable ({reason}). Missing capabilities: [{missingCapabilities}]")]
    public static partial void GpuDeviceUnavailable(ILogger logger, GpuBackend backend, GpuDeviceUnavailableReason reason, string missingCapabilities, Exception ex);

    [LoggerMessage(LogLevel.Critical, "No backend for the {request} renderer could create a device. Tried: [{candidates}]")]
    public static partial void NoGpuDeviceAvailable(ILogger logger, RendererRequest request, string candidates);

    [LoggerMessage(LogLevel.Information, "Creating game window...")]
    public static partial void CreatingWindow(ILogger logger);

    [LoggerMessage(LogLevel.Information, "Entering game loop...")]
    public static partial void EnteringGameLoop(ILogger logger);

    [LoggerMessage(LogLevel.Critical, "The game loop stopped on an unhandled exception")]
    public static partial void GameLoopFailed(ILogger logger, Exception ex);

    [LoggerMessage(LogLevel.Information, "Shutting down...")]
    public static partial void ShuttingDown(ILogger logger);

    [LoggerMessage(LogLevel.Information, "Shutdown complete")]
    public static partial void ShutdownComplete(ILogger logger);
}