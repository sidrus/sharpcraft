using Microsoft.Extensions.Logging;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Client.Shaders;

public sealed partial class ShaderHotReloader
{
    [LoggerMessage(LogLevel.Information, "Watching shader sources in {sourceRoot} for {backend} hot reload")]
    partial void LogWatching(string sourceRoot, GpuBackend backend);

    [LoggerMessage(LogLevel.Information, "Compiled {count} shader entries to seed hot reload")]
    partial void LogSeeded(int count);

    [LoggerMessage(LogLevel.Information, "Reloaded shader {name}")]
    partial void LogShaderReloaded(string name);

    [LoggerMessage(LogLevel.Error, "Shader {name} failed to compile at {file}({line},{column}) with {message}, and the previous pipeline stays in use")]
    partial void LogCompileError(string name, string file, int line, int column, string message);

    [LoggerMessage(LogLevel.Error, "Could not read the source of shader {name}, and the previous pipeline stays in use")]
    partial void LogSourceUnreadable(string name, Exception exception);

    [LoggerMessage(LogLevel.Error, "Shader hot reload failed")]
    partial void LogReloadFailed(Exception exception);

    [LoggerMessage(LogLevel.Error, "The shader source watcher failed")]
    partial void LogWatcherFailed(Exception exception);

    [LoggerMessage(LogLevel.Trace, "Shader hot reload stopped")]
    partial void LogStopped();
}
