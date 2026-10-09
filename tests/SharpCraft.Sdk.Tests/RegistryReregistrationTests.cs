using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SharpCraft.Engine;
using SharpCraft.Engine.Commands;

namespace SharpCraft.Sdk.Tests;

public class RegistryReregistrationTests
{
    private sealed class TestResource
    {
    }

    [Fact]
    public void Register_IdAlreadyRegistered_ShouldReplaceTheExistingItem()
    {
        var registry = new Registry<TestResource>();
        var replacement = new TestResource();
        registry.Register("mod:test", new TestResource());

        registry.Register("mod:test", replacement);

        registry.Get("mod:test").Should().BeSameAs(replacement);
    }

    [Fact]
    public void Count_IdAlreadyRegistered_ShouldNotGrow()
    {
        var registry = new Registry<TestResource>();
        registry.Register("mod:test", new TestResource());

        registry.Register("mod:test", new TestResource());

        registry.Count.Should().Be(1);
    }

    [Fact]
    public void RegisterCommand_NameAlreadyRegistered_ShouldReplaceTheExistingHandler()
    {
        var registry = new CommandRegistry(NullLogger.Instance);
        var handled = string.Empty;
        registry.RegisterCommand("greet", _ => handled = "first");

        registry.RegisterCommand("greet", _ => handled = "second");
        registry.ExecuteCommand("/greet");

        handled.Should().Be("second");
    }
}
