using Microsoft.Extensions.Logging;
using Xunit.Abstractions;

namespace SharpCraft.Rendering.TestSupport;

/// <summary>
/// Routes device logs, including validation messages, to xUnit's diagnostic output, because fixtures have no test output helper.
/// </summary>
/// <param name="sink">The xUnit diagnostic message sink.</param>
internal sealed class MessageSinkLoggerProvider(IMessageSink sink) : ILoggerProvider
{
    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new MessageSinkLogger(sink, categoryName);

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
