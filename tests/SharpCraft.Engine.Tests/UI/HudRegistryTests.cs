using AwesomeAssertions;
using SharpCraft.Engine.UI;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Engine.Tests.UI;

public class HudRegistryTests
{
    /// <summary>A HUD that records nothing, used only to occupy a name in the registry.</summary>
    private sealed class StubHud(string name) : IHud
    {
        public string Name { get; } = name;

        public void Draw(double deltaTime, IGui gui, IHudContext context)
        {
        }
    }

    [Fact]
    public void RegisterHud_DistinctNames_ShouldKeepBoth()
    {
        var registry = new HudRegistry();

        registry.RegisterHud(new StubHud("First"));
        registry.RegisterHud(new StubHud("Second"));

        registry.RegisteredHuds.Select(hud => hud.Name).Should().Equal("First", "Second");
    }

    [Fact]
    public void RegisterHud_NameAlreadyRegistered_ShouldReplaceTheExistingHud()
    {
        var registry = new HudRegistry();
        var replacement = new StubHud("Main");
        registry.RegisterHud(new StubHud("Main"));

        registry.RegisterHud(replacement);

        registry.RegisteredHuds.Should().ContainSingle().Which.Should().BeSameAs(replacement);
    }

    [Fact]
    public void RegisterHud_NameAlreadyRegistered_ShouldKeepItsOriginalPosition()
    {
        var registry = new HudRegistry();
        registry.RegisterHud(new StubHud("First"));
        registry.RegisterHud(new StubHud("Second"));

        registry.RegisterHud(new StubHud("First"));

        registry.RegisteredHuds.Select(hud => hud.Name).Should().Equal("First", "Second");
    }

    [Fact]
    public void RegisterHud_CallbackNameAlreadyRegistered_ShouldReplaceTheExistingCallback()
    {
        var registry = new HudRegistry();
        registry.RegisterHud("Overlay", _ => { });

        registry.RegisterHud("Overlay", _ => { });

        registry.RegisteredHuds.Should().ContainSingle();
    }
}
