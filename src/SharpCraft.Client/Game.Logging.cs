using Microsoft.Extensions.Logging;

namespace SharpCraft.Client;

public partial class Game
{
    [LoggerMessage(LogLevel.Error, "Failed to load game")]
    partial void LogGameLoadFailed(Exception ex);

    [LoggerMessage(LogLevel.Error, "World update task failed")]
    partial void LogWorldUpdateTaskFailed(Exception ex);

    [LoggerMessage(LogLevel.Information, "Placed torch at ({x}, {y}, {z}); {count} torch(es) total")]
    partial void LogTorchPlaced(float x, float y, float z, int count);

    [LoggerMessage(LogLevel.Information, "Reloaded content: {blockCount} block(s), {chunkCount} chunk(s) queued for re-mesh")]
    partial void LogContentReloaded(int blockCount, int chunkCount);

    [LoggerMessage(LogLevel.Error, "Content reload failed")]
    partial void LogContentReloadFailed(Exception ex);

    [LoggerMessage(LogLevel.Information, "Applied scene preset {scene}, which freezes the player and pauses world time")]
    partial void LogSceneApplied(string scene);
}
