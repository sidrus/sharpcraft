using AwesomeAssertions;
using NSubstitute;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Jobs;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;
using System.Numerics;
using WorldClass = SharpCraft.Engine.Universe.World;

namespace SharpCraft.Engine.Tests.Universe;

public class VoxelRaycastTests
{
    private static readonly ResourceLocation Stone = new("sharpcraft", "stone");
    private static readonly ResourceLocation Water = new("sharpcraft", "water");

    private static WorldClass CreateWorld()
    {
        var blocks = new BlockRegistry();
        blocks.Register(Stone, new BlockDefinition(Stone, "Stone"));
        blocks.Register(Water, new BlockDefinition(Water, "Water", BlockFlags.Transparent | BlockFlags.Fluid));
        return new WorldClass(Substitute.For<IWorldGenerator>(), 0, blocks, Substitute.For<IJobScheduler>());
    }

    [Fact]
    public void TryHit_SolidBlockAheadOfRay_ShouldReturnItsCoordinates()
    {
        var world = CreateWorld();
        world.SetBlock(0, 64, 5, Stone);

        var found = VoxelRaycast.TryHit(world, new Vector3(0.5f, 64.5f, 0.5f), new Vector3(0, 0, 1), 8f, out var hit);

        found.Should().BeTrue();
        hit.Should().Be(new VoxelHit(0, 64, 5, Direction.North));
    }

    [Fact]
    public void TryHit_RayTravellingDownward_ShouldReportTopFace()
    {
        var world = CreateWorld();
        world.SetBlock(0, 60, 0, Stone);

        VoxelRaycast.TryHit(world, new Vector3(0.5f, 64.5f, 0.5f), new Vector3(0, -1, 0), 8f, out var hit);

        hit.Should().Be(new VoxelHit(0, 60, 0, Direction.Up));
    }

    [Fact]
    public void TryHit_RayTravellingTowardsNegativeX_ShouldReportEastFace()
    {
        var world = CreateWorld();
        world.SetBlock(-3, 64, 0, Stone);

        VoxelRaycast.TryHit(world, new Vector3(-0.5f, 64.5f, 0.5f), new Vector3(-1, 0, 0), 8f, out var hit);

        hit.Should().Be(new VoxelHit(-3, 64, 0, Direction.East));
    }

    [Fact]
    public void TryHit_OnlyEmptySpaceAhead_ShouldReturnFalse()
    {
        var world = CreateWorld();

        var found = VoxelRaycast.TryHit(world, new Vector3(0.5f, 64.5f, 0.5f), new Vector3(0, 0, 1), 8f, out _);

        found.Should().BeFalse();
    }

    [Fact]
    public void TryHit_SolidBlockBeyondMaxDistance_ShouldReturnFalse()
    {
        var world = CreateWorld();
        world.SetBlock(0, 64, 5, Stone);

        var found = VoxelRaycast.TryHit(world, new Vector3(0.5f, 64.5f, 0.5f), new Vector3(0, 0, 1), 3f, out _);

        found.Should().BeFalse();
    }

    [Fact]
    public void TryHit_FluidBetweenOriginAndSolidBlock_ShouldReturnTheSolidBlock()
    {
        var world = CreateWorld();
        world.SetBlock(0, 64, 3, Water);
        world.SetBlock(0, 64, 5, Stone);

        VoxelRaycast.TryHit(world, new Vector3(0.5f, 64.5f, 0.5f), new Vector3(0, 0, 1), 8f, out var hit);

        hit.Should().Be(new VoxelHit(0, 64, 5, Direction.North));
    }

    [Fact]
    public void TryHit_OriginInsideSolidBlock_ShouldReturnThatBlock()
    {
        var world = CreateWorld();
        world.SetBlock(0, 64, 0, Stone);

        VoxelRaycast.TryHit(world, new Vector3(0.5f, 64.5f, 0.5f), new Vector3(0, 0, 1), 8f, out var hit);

        (hit.X, hit.Y, hit.Z).Should().Be((0, 64, 0));
    }

    [Fact]
    public void TryHit_DiagonalRay_ShouldReturnTheFirstBlockCrossed()
    {
        var world = CreateWorld();
        world.SetBlock(2, 64, 2, Stone);
        world.SetBlock(4, 64, 4, Stone);

        VoxelRaycast.TryHit(world, new Vector3(0.5f, 64.5f, 0.5f), Vector3.Normalize(new Vector3(1, 0, 1)), 16f, out var hit);

        (hit.X, hit.Y, hit.Z).Should().Be((2, 64, 2));
    }

    [Fact]
    public void Adjacent_HitOnNorthFace_ShouldBeTheCellInFrontOfIt()
    {
        var hit = new VoxelHit(0, 64, 5, Direction.North);

        hit.Adjacent.Should().Be((0, 64, 4));
    }
}
