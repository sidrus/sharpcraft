using Microsoft.Extensions.Logging;

namespace SharpCraft.Engine.Commands;

public sealed partial class CommandRegistry
{
    [LoggerMessage(LogLevel.Warning, "Command {command} threw while executing")]
    partial void LogCommandFailed(string command, Exception ex);
}
