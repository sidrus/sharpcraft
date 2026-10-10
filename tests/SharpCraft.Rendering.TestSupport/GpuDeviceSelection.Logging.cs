using Microsoft.Extensions.Logging;

namespace SharpCraft.Rendering.TestSupport;

public sealed partial class GpuDeviceSelection
{
    [LoggerMessage(LogLevel.Warning, "The backend has no hardware adapter, so the GPU tests use its software adapter")]
    partial void LogSoftwareFallback(Exception exception);
}
