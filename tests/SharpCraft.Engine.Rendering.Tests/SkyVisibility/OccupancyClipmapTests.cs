using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.SkyVisibility;

namespace SharpCraft.Engine.Rendering.Tests.SkyVisibility;

public sealed class OccupancyClipmapTests : IDisposable
{
    private const int LevelSize = 64;
    private const int OutsideLevelZeroBlocks = 40;
    private const float SnapAlignment = 32.0f;
    private const float LevelZeroSnapBlocks = 8.0f;

    private static readonly int[] _levels = [0, 1, 2];

    private readonly Faker _faker = new();
    private readonly OccupancyWorld _world = new();
    private readonly OccupancyClipmap _clipmap = new();

    [Fact]
    public void SetChunk_WhenChunkHoldsABlockNearTheCamera_ShouldSetItsCellInEveryLevel()
    {
        var camera = DrawCamera();
        var block = DrawBlockNear(camera);
        _clipmap.Recenter(camera);

        _clipmap.SetChunk(ChunkOccupancy.Build(_world.PlaceBlock(block, OccupancyWorld.Stone)));

        foreach (var level in _levels)
        {
            DecodeLevel(level).Should().Equal(FindCell(level, block));
        }
    }

    [Fact]
    public void SetChunk_WhenBlockIsOutsideLevelZero_ShouldSetOnlyLevelsOneAndTwo()
    {
        var camera = DrawCamera();
        var block = new GridPosition((int)MathF.Floor(camera.X) + OutsideLevelZeroBlocks, (int)MathF.Floor(camera.Y), (int)MathF.Floor(camera.Z));
        _clipmap.Recenter(camera);

        _clipmap.SetChunk(ChunkOccupancy.Build(_world.PlaceBlock(block, OccupancyWorld.Stone)));

        _levels.Select(level => DecodeLevel(level)).Should().SatisfyRespectively(
            levelZero => levelZero.Should().BeEmpty(),
            levelOne => levelOne.Should().Equal(FindCell(1, block)),
            levelTwo => levelTwo.Should().Equal(FindCell(2, block)));
    }

    [Fact]
    public void SetChunk_WhenOccupancyIsReplaced_ShouldClearTheOldCells()
    {
        var camera = DrawCamera();
        var oldBlock = DrawBlockNear(camera);
        var newBlock = oldBlock with { Y = oldBlock.Y + _faker.Random.Int(1, 8) };
        using var newWorld = new OccupancyWorld();
        _clipmap.Recenter(camera);
        _clipmap.SetChunk(ChunkOccupancy.Build(_world.PlaceBlock(oldBlock, OccupancyWorld.Stone)));

        _clipmap.SetChunk(ChunkOccupancy.Build(newWorld.PlaceBlock(newBlock, OccupancyWorld.Stone)));

        DecodeLevel(0).Should().Equal(FindCell(0, newBlock));
    }

    [Fact]
    public void Retain_WhenChunkIsNotLoaded_ShouldEmptyEveryLevelAndZeroTheTops()
    {
        var camera = DrawCamera();
        _clipmap.Recenter(camera);
        _clipmap.SetChunk(ChunkOccupancy.Build(_world.PlaceBlock(DrawBlockNear(camera), OccupancyWorld.Stone)));

        _clipmap.Retain([]);

        _levels.SelectMany(level => DecodeLevel(level)).Should().BeEmpty();
        _clipmap.Tops.Should().Equal(0, 0, 0);
    }

    [Fact]
    public void Retain_WhenChunkIsLoaded_ShouldKeepItsCells()
    {
        var camera = DrawCamera();
        var block = DrawBlockNear(camera);
        var chunk = _world.PlaceBlock(block, OccupancyWorld.Stone);
        _clipmap.Recenter(camera);
        _clipmap.SetChunk(ChunkOccupancy.Build(chunk));

        _clipmap.Retain([chunk]);

        DecodeLevel(0).Should().Equal(FindCell(0, block));
    }

    [Fact]
    public void Tops_WhenABlockIsSet_ShouldBeTheTopFaceOfItsCellInEachLevel()
    {
        var camera = DrawCamera();
        var block = DrawBlockNear(camera);
        _clipmap.Recenter(camera);

        _clipmap.SetChunk(ChunkOccupancy.Build(_world.PlaceBlock(block, OccupancyWorld.Stone)));

        _clipmap.Tops.Should().Equal(_levels.Select(level => ((block.Y >> level) + 1) << level));
    }

    [Fact]
    public void Recenter_WhenCameraMovesWithinItsSnap_ShouldKeepOriginsAndReportNoDirtyLevel()
    {
        var camera = DrawSnapAlignedCamera();
        _clipmap.Recenter(camera);
        var origins = _clipmap.Origins.ToList();
        _clipmap.TakeDirtyLevels();

        _clipmap.Recenter(camera + new Vector3(_faker.Random.Float(0.0f, 7.0f), _faker.Random.Float(0.0f, 7.0f), _faker.Random.Float(0.0f, 7.0f)));

        _clipmap.Origins.Should().Equal(origins);
        _clipmap.TakeDirtyLevels().Should().BeEmpty();
    }

    [Fact]
    public void Recenter_WhenCameraMovesPastLevelZeroSnap_ShouldMoveOnlyLevelZeroAndKeepTheBlockInPlace()
    {
        var camera = DrawSnapAlignedCamera();
        var block = DrawBlockNear(camera);
        _clipmap.Recenter(camera);
        _clipmap.SetChunk(ChunkOccupancy.Build(_world.PlaceBlock(block, OccupancyWorld.Stone)));
        var origin = _clipmap.Origins[0];
        _clipmap.TakeDirtyLevels();

        _clipmap.Recenter(camera + new Vector3(LevelZeroSnapBlocks, 0.0f, 0.0f));

        _clipmap.TakeDirtyLevels().Should().Equal(0);
        _clipmap.Origins[0].Should().Be(origin with { X = origin.X + (int)LevelZeroSnapBlocks });
        DecodeLevel(0).Should().Equal(FindCell(0, block));
    }

    [Fact]
    public void TakeDirtyLevels_WhenConstructed_ShouldReturnEveryLevel()
    {
        var dirty = _clipmap.TakeDirtyLevels();

        dirty.Should().Equal(_levels);
    }

    [Fact]
    public void TakeDirtyLevels_WhenCalledTwice_ShouldReturnNothingTheSecondTime()
    {
        _clipmap.TakeDirtyLevels();

        var dirty = _clipmap.TakeDirtyLevels();

        dirty.Should().BeEmpty();
    }

    public void Dispose()
    {
        _world.Dispose();
    }

    private Vector3 DrawCamera() => new(_faker.Random.Float(-2000.0f, 2000.0f), _faker.Random.Float(30.0f, 220.0f), _faker.Random.Float(-2000.0f, 2000.0f));

    private Vector3 DrawSnapAlignedCamera() => new(
        (_faker.Random.Int(-60, 60) * SnapAlignment) + _faker.Random.Float(0.0f, 0.9f),
        (_faker.Random.Int(1, 6) * SnapAlignment) + _faker.Random.Float(0.0f, 0.9f),
        (_faker.Random.Int(-60, 60) * SnapAlignment) + _faker.Random.Float(0.0f, 0.9f));

    private GridPosition DrawBlockNear(Vector3 camera) => new(
        (int)MathF.Floor(camera.X) + _faker.Random.Int(-8, 8),
        (int)MathF.Floor(camera.Y) + _faker.Random.Int(-8, 8),
        (int)MathF.Floor(camera.Z) + _faker.Random.Int(-8, 8));

    private GridPosition FindCell(int level, GridPosition block)
    {
        var origin = _clipmap.Origins[level];
        return new GridPosition((block.X - origin.X) >> level, (block.Y - origin.Y) >> level, (block.Z - origin.Z) >> level);
    }

    private IReadOnlyList<GridPosition> DecodeLevel(int level) => OccupancyCells.DecodeCells(_clipmap.ReadLevel(level), LevelSize, LevelSize);
}
