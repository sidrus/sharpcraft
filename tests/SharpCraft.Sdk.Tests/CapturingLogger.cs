using Microsoft.Extensions.Logging;

namespace SharpCraft.Sdk.Tests;

/// <summary>
/// Records the level of every entry written, so a test can observe what was logged.
/// </summary>
public sealed class CapturingLogger : ILogger
{
    private readonly List<LogLevel> _levels = [];

    public IReadOnlyList<LogLevel> Levels => _levels;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull =>
        null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        _levels.Add(logLevel);
    }
}
