using Microsoft.Extensions.Logging;
using SharpCraft.Sdk.Commands;
using SharpCraft.Sdk.Universe;
using System.Collections.Concurrent;

namespace SharpCraft.Engine.Commands;

/// <summary>
/// Runtime implementation of the command registry.
/// </summary>
public sealed partial class CommandRegistry(ILogger logger) : ICommandRegistry
{
    private readonly ConcurrentDictionary<string, Action<CommandContext>> _commands = new();

    public IReadOnlyDictionary<string, Action<CommandContext>> All => _commands;

    public void RegisterCommand(string name, Action<CommandContext> handler)
    {
        _commands[name.TrimStart('/').ToLower()] = handler;
    }

    public bool ExecuteCommand(string input, IPlayer? player = null)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        input = input.TrimStart('/');
        var parts = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        var commandName = parts[0].ToLower();
        var args = parts.Skip(1).ToArray();

        if (_commands.TryGetValue(commandName, out var handler))
        {
            try
            {
                handler(new CommandContext(player != null ? "Player" : "System", args, player));
                return true;
            }
            catch (Exception e)
            {
                LogCommandFailed(commandName, e);
                return false;
            }
        }

        return false;
    }
}
