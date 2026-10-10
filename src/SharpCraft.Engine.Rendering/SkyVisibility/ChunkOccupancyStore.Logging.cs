using Microsoft.Extensions.Logging;

namespace SharpCraft.Engine.Rendering.SkyVisibility;

public sealed partial class ChunkOccupancyStore
{
    [LoggerMessage(LogLevel.Warning, "Occupancy build failed for chunk {ChunkX},{ChunkZ}")]
    private partial void LogBuildFailed(int chunkX, int chunkZ, Exception exception);
}
