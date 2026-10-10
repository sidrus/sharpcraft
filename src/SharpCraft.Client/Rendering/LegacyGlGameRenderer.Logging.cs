using Microsoft.Extensions.Logging;
using Silk.NET.OpenGL;

namespace SharpCraft.Client.Rendering;

public sealed partial class LegacyGlGameRenderer
{
    [LoggerMessage(LogLevel.Information, "Creating OpenGL context...")]
    partial void LogCreatingOpenglContext();

    [LoggerMessage(LogLevel.Information, "OpenGL context created.")]
    partial void LogOpenglContextCreated();

    [LoggerMessage(LogLevel.Error, "GL [{source}/{type}] id={id}: {message}")]
    partial void LogGlError(GLEnum source, GLEnum type, int id, string? message);

    [LoggerMessage(LogLevel.Warning, "GL [{source}/{type}] id={id}: {message}")]
    partial void LogGlWarning(GLEnum source, GLEnum type, int id, string? message);

    [LoggerMessage(LogLevel.Information, "GL [{source}/{type}] id={id}: {message}")]
    partial void LogGlInfo(GLEnum source, GLEnum type, int id, string? message);

    [LoggerMessage(LogLevel.Warning, "MakeCurrent failed during disposal")]
    partial void LogMakeCurrentFailed(Exception ex);
}
