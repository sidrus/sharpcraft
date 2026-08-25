using AwesomeAssertions;
using SharpCraft.Client.Gameplay;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Physics.Collision;
using System.Numerics;

namespace SharpCraft.Client.Tests.Gameplay;

public class BlockPlacementTests
{
    private static readonly Block Solid = new(1, BlockFlags.Solid);
    private static readonly Block Fluid = new(2, BlockFlags.Fluid | BlockFlags.Transparent);

    private static Aabb PlayerAt(float x, float y, float z) =>
        Aabb.FromPositionSize(new Vector3(x, y, z), new Vector3(0.6f, 1.8f, 0.6f));

    [Fact]
    public void CanPlace_TargetCellIsAir_ShouldBeTrue()
    {
        BlockPlacement.CanPlace(Block.Air, PlayerAt(0.5f, 64f, 0.5f), 5, 64, 5)
            .Should().BeTrue();
    }

    [Fact]
    public void CanPlace_TargetCellIsSolid_ShouldBeFalse()
    {
        BlockPlacement.CanPlace(Solid, PlayerAt(0.5f, 64f, 0.5f), 5, 64, 5)
            .Should().BeFalse();
    }

    [Fact]
    public void CanPlace_TargetCellHoldsFluid_ShouldBeTrue()
    {
        BlockPlacement.CanPlace(Fluid, PlayerAt(0.5f, 64f, 0.5f), 5, 64, 5)
            .Should().BeTrue();
    }

    [Fact]
    public void CanPlace_TargetCellOverlapsPlayer_ShouldBeFalse()
    {
        BlockPlacement.CanPlace(Block.Air, PlayerAt(0.5f, 64f, 0.5f), 0, 64, 0)
            .Should().BeFalse();
    }

    [Fact]
    public void CanPlace_TargetCellClipsPlayerHead_ShouldBeFalse()
    {
        BlockPlacement.CanPlace(Block.Air, PlayerAt(0.5f, 64f, 0.5f), 0, 65, 0)
            .Should().BeFalse();
    }

    [Fact]
    public void CanPlace_TargetCellClearsPlayerHead_ShouldBeTrue()
    {
        BlockPlacement.CanPlace(Block.Air, PlayerAt(0.5f, 64f, 0.5f), 0, 66, 0)
            .Should().BeTrue();
    }
}
