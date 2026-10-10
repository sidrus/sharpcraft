using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.SkyVisibility;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Resources;

namespace SharpCraft.Engine.Rendering.Tests.SkyVisibility;

public sealed class ChunkOccupancyTests : IDisposable
{
    private const int ChunkSize = 16;
    private const int ChunkHeight = 256;

    private readonly Faker _faker = new();
    private readonly OccupancyWorld _world = new();
    private readonly int _chunkX;
    private readonly int _chunkZ;

    public ChunkOccupancyTests()
    {
        _chunkX = _faker.Random.Int(-100, 100);
        _chunkZ = _faker.Random.Int(-100, 100);
    }

    [Fact]
    public void Build_WhenOccludingBlocksArePlaced_ShouldSetExactlyTheirMipZeroCells()
    {
        var locals = Enumerable.Range(0, _faker.Random.Int(1, 40))
            .Select(_ => DrawLocalPosition())
            .Distinct()
            .ToList();
        var chunk = PlaceBlocks(locals, OccupancyWorld.Stone);

        var occupancy = ChunkOccupancy.Build(chunk);

        OccupancyCells.DecodeCells(occupancy.ReadMip(0), ChunkSize, ChunkSize).Should().BeEquivalentTo(locals);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Build_WhenOnlyTransparentBlocksArePlaced_ShouldLeaveEveryCellEmpty(int mip)
    {
        var locals = Enumerable.Range(0, _faker.Random.Int(1, 40))
            .Select(_ => DrawLocalPosition())
            .ToList();
        var chunk = PlaceBlocks(locals, OccupancyWorld.Water);

        var occupancy = ChunkOccupancy.Build(chunk);

        OccupancyCells.DecodeCells(occupancy.ReadMip(mip), ChunkSize >> mip, ChunkSize >> mip).Should().BeEmpty();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Build_WhenOneOccludingBlockIsPlaced_ShouldSetOnlyTheCoarserCellContainingIt(int mip)
    {
        var local = DrawLocalPosition();
        var chunk = _world.PlaceBlock(ToWorld(local), OccupancyWorld.Stone);

        var occupancy = ChunkOccupancy.Build(chunk);

        OccupancyCells.DecodeCells(occupancy.ReadMip(mip), ChunkSize >> mip, ChunkSize >> mip).Should().Equal(new GridPosition(local.X >> mip, local.Y >> mip, local.Z >> mip));
    }

    public void Dispose()
    {
        _world.Dispose();
    }

    private Chunk PlaceBlocks(IReadOnlyList<GridPosition> locals, ResourceLocation block)
    {
        var chunk = _world.PlaceBlock(ToWorld(locals[0]), block);
        foreach (var local in locals.Skip(1))
        {
            _world.PlaceBlock(ToWorld(local), block);
        }

        return chunk;
    }

    private GridPosition DrawLocalPosition() => new(_faker.Random.Int(0, ChunkSize - 1), _faker.Random.Int(0, ChunkHeight - 1), _faker.Random.Int(0, ChunkSize - 1));

    private GridPosition ToWorld(GridPosition local) => new((_chunkX * ChunkSize) + local.X, local.Y, (_chunkZ * ChunkSize) + local.Z);
}
