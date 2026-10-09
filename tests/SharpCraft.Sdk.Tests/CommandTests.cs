using AwesomeAssertions;
using Bogus;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SharpCraft.Engine.Commands;

namespace SharpCraft.Sdk.Tests;

public class CommandTests
{
    [Fact]
    public void RegisterCommand_ShouldExecuteHandler()
    {
        var registry = new CommandRegistry(NullLogger.Instance);
        var executed = false;
        IReadOnlyList<string> receivedArgs = [];

        registry.RegisterCommand("test", ctx =>
        {
            executed = true;
            receivedArgs = ctx.Args;
        });

        var success = registry.ExecuteCommand("/test arg1 arg2");

        success.Should().BeTrue();
        executed.Should().BeTrue();
        receivedArgs.Should().Equal("arg1", "arg2");
    }

    [Fact]
    public void ExecuteCommand_WithoutSlash_ShouldStillWork()
    {
        var registry = new CommandRegistry(NullLogger.Instance);
        var executed = false;

        registry.RegisterCommand("test", _ => executed = true);

        var success = registry.ExecuteCommand("test");

        success.Should().BeTrue();
        executed.Should().BeTrue();
    }

    [Fact]
    public void ExecuteCommand_UnknownCommand_ShouldReturnFalse()
    {
        var registry = new CommandRegistry(NullLogger.Instance);

        var success = registry.ExecuteCommand("/unknown");

        success.Should().BeFalse();
    }

    [Fact]
    public void ExecuteCommand_WhenTheHandlerThrows_ShouldLogAWarning()
    {
        var logger = new CapturingLogger();
        var registry = new CommandRegistry(logger);
        var name = new Faker().Lorem.Word().ToLowerInvariant();
        registry.RegisterCommand(name, _ => throw new InvalidOperationException());

        registry.ExecuteCommand(name);

        logger.Levels.Should().Equal(LogLevel.Warning);
    }
}