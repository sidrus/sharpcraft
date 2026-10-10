using Microsoft.Extensions.Logging;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace SharpCraft.Rendering.TestSupport;

/// <summary>
/// Writes one category's log entries to xUnit's diagnostic output.
/// </summary>
/// <param name="sink">The xUnit diagnostic message sink.</param>
/// <param name="category">The logger's category.</param>
internal sealed class MessageSinkLogger(IMessageSink sink, string category) : ILogger
{
    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var message = exception is null
            ? $"[{logLevel}] {category}: {formatter(state, exception)}"
            : $"[{logLevel}] {category}: {formatter(state, exception)}{Environment.NewLine}{exception}";
        sink.OnMessage(new DiagnosticMessage(message));
    }
}
