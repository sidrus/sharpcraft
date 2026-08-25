using AwesomeAssertions;
using SharpCraft.Engine.Blocks;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Resources;

namespace SharpCraft.Engine.Tests.Blocks;

public class BlockRegistryReregistrationTests
{
    private static readonly ResourceLocation Grass = new("test", "grass");
    private static readonly ResourceLocation Stone = new("test", "stone");

    [Fact]
    public void Register_LocationAlreadyRegistered_ShouldKeepItsOriginalNumericId()
    {
        var registry = new BlockRegistry();
        registry.Register(Grass, new BlockDefinition(Grass, "Grass"));
        var original = registry.GetId(Grass);

        registry.Register(Grass, new BlockDefinition(Grass, "Grass", Friction: 0.1f));

        registry.GetId(Grass).Should().Be(original);
    }

    [Fact]
    public void GetById_AfterReregistration_ShouldReturnTheReplacementDefinition()
    {
        var registry = new BlockRegistry();
        registry.Register(Grass, new BlockDefinition(Grass, "Grass"));
        var replacement = new BlockDefinition(Grass, "Grass", Friction: 0.1f);

        registry.Register(Grass, replacement);

        registry.GetById(registry.GetId(Grass)).Should().Be(replacement);
    }

    [Fact]
    public void Register_LocationAlreadyRegistered_ShouldNotShiftOtherBlockIds()
    {
        var registry = new BlockRegistry();
        registry.Register(Grass, new BlockDefinition(Grass, "Grass"));
        registry.Register(Stone, new BlockDefinition(Stone, "Stone"));

        registry.Register(Grass, new BlockDefinition(Grass, "Grass", Friction: 0.1f));

        registry.GetId(Stone).Should().Be(2);
    }

    [Fact]
    public void Register_EveryBlockReregistered_ShouldLeaveTheIdSpaceUnchanged()
    {
        var registry = new BlockRegistry();
        registry.Register(Grass, new BlockDefinition(Grass, "Grass"));
        registry.Register(Stone, new BlockDefinition(Stone, "Stone"));

        registry.Register(Grass, new BlockDefinition(Grass, "Grass"));
        registry.Register(Stone, new BlockDefinition(Stone, "Stone"));

        registry.GetById(3).Should().BeNull();
    }
}
