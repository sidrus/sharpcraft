using AwesomeAssertions;
using SharpCraft.Client.Gameplay;
using SharpCraft.Sdk.Resources;

namespace SharpCraft.Client.Tests.Gameplay;

public class HotbarTests
{
    private static readonly ResourceLocation Grass = new("sharpcraft", "grass");
    private static readonly ResourceLocation Dirt = new("sharpcraft", "dirt");
    private static readonly ResourceLocation Stone = new("sharpcraft", "stone");

    private static Hotbar Filled() => new([Grass, Dirt, Stone]);

    [Fact]
    public void Selected_ByDefault_ShouldBeTheFirstSlot()
    {
        Filled().Selected.Should().Be(Grass);
    }

    [Fact]
    public void Cycle_ForwardPastLastSlot_ShouldWrapToFirst()
    {
        var hotbar = Filled();

        hotbar.Cycle(4);

        hotbar.Selected.Should().Be(Dirt);
    }

    [Fact]
    public void Cycle_BackwardFromFirstSlot_ShouldWrapToLast()
    {
        var hotbar = Filled();

        hotbar.Cycle(-1);

        hotbar.Selected.Should().Be(Stone);
    }

    [Fact]
    public void Select_ValidIndex_ShouldChangeSelection()
    {
        var hotbar = Filled();

        hotbar.Select(2);

        hotbar.Selected.Should().Be(Stone);
    }

    [Fact]
    public void Select_IndexBeyondSlotCount_ShouldKeepCurrentSelection()
    {
        var hotbar = Filled();
        hotbar.Select(1);

        hotbar.Select(9);

        hotbar.Selected.Should().Be(Dirt);
    }

    [Fact]
    public void Selected_WithoutSlots_ShouldBeNull()
    {
        new Hotbar([]).Selected.Should().BeNull();
    }

    [Fact]
    public void Cycle_WithoutSlots_ShouldLeaveSelectionEmpty()
    {
        var hotbar = new Hotbar([]);

        hotbar.Cycle(1);

        hotbar.Selected.Should().BeNull();
    }
}
