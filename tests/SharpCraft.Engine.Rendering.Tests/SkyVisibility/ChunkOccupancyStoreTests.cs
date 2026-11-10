using System.Diagnostics;
using AwesomeAssertions;
using Bogus;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SharpCraft.Engine.Jobs;
using SharpCraft.Engine.Rendering.SkyVisibility;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Rendering.Tests.SkyVisibility;

public sealed class ChunkOccupancyStoreTests : IDisposable
{
    private const int ChunkSize = 16;
    private const int ChunkHeight = 256;

    private static readonly TimeSpan _buildTimeout = TimeSpan.FromSeconds(10);

    private readonly Faker _faker = new();
    private readonly OccupancyWorld _world = new();
    private readonly JobScheduler _jobs;
    private readonly ChunkOccupancyStore _store;

    public ChunkOccupancyStoreTests()
    {
        _jobs = new JobScheduler(_faker.Random.Int(1, 4));
        _store = new ChunkOccupancyStore(_jobs, NullLogger<ChunkOccupancyStore>.Instance);
    }

    [Fact]
    public void TakeCompleted_WhenChunksWithOccludingBlocksAreEnqueued_ShouldReturnOneMatchingOccupancyPerChunk()
    {
        var chunks = Enumerable.Range(0, _faker.Random.Int(1, 8))
            .Select(_ => (X: _faker.Random.Int(-100, 100), Z: _faker.Random.Int(-100, 100)))
            .Distinct()
            .Select(PlaceStones)
            .ToList();

        _store.Enqueue(chunks);
        var occupancies = TakeUntilBuilt().SelectMany(batch => batch).ToList();

        occupancies
            .ToDictionary(occupancy => (occupancy.X, occupancy.Z), occupancy => occupancy.ReadMip(0).ToArray())
            .Should()
            .BeEquivalentTo(chunks.ToDictionary(chunk => (chunk.X, chunk.Z), chunk => ChunkOccupancy.Build(chunk).ReadMip(0).ToArray()));
    }

    [Fact]
    public void TakeCompleted_WhenChunkIsEditedAndEnqueuedAgain_ShouldEndWithTheEditOnceAcrossCalls()
    {
        var chunkX = _faker.Random.Int(-100, 100);
        var chunkZ = _faker.Random.Int(-100, 100);
        var chunk = _world.PlaceBlock(ToWorld(chunkX, chunkZ, DrawLocalPosition()), OccupancyWorld.Stone);
        var edit = DrawLocalPosition();

        _store.Enqueue([chunk]);
        _world.PlaceBlock(ToWorld(chunkX, chunkZ, edit), OccupancyWorld.Stone);
        _store.Enqueue([chunk]);
        var batches = TakeUntilBuilt()
            .Where(batch => batch.Count > 0)
            .ToList();

        batches.Select(batch => batch.Count).Should().AllBeEquivalentTo(1);
        OccupancyCells.DecodeCells(batches[^1].Single().ReadMip(0), ChunkSize, ChunkSize).Should().Contain(edit);
    }

    [Fact]
    public void TakeCompleted_WhenOneBuildThrows_ShouldFinishItAndReturnOnlyTheOtherChunks()
    {
        var failing = Substitute.For<IChunk>();
        failing.X.Returns(_faker.Random.Int(-100, 100));
        failing.Z.Returns(_faker.Random.Int(-100, 100));
        failing.GetBlock(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int>()).Throws(new InvalidOperationException(_faker.Lorem.Sentence()));
        var chunk = PlaceStones((_faker.Random.Int(-100, 100), _faker.Random.Int(-100, 100)));

        _store.Enqueue([failing, chunk]);
        var occupancies = TakeUntilBuilt().SelectMany(batch => batch).ToList();

        occupancies.Select(occupancy => (occupancy.X, occupancy.Z)).Should().Equal((chunk.X, chunk.Z));
    }

    public void Dispose()
    {
        _jobs.Dispose();
        _world.Dispose();
    }

    private List<IReadOnlyList<ChunkOccupancy>> TakeUntilBuilt()
    {
        var batches = new List<IReadOnlyList<ChunkOccupancy>>();
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < _buildTimeout)
        {
            var finished = _store.PendingCount == 0;
            batches.Add(_store.TakeCompleted());
            if (finished)
            {
                return batches;
            }

            Thread.Sleep(1);
        }

        throw new TimeoutException($"The occupancy builds did not finish within {_buildTimeout}.");
    }

    private Chunk PlaceStones((int X, int Z) coordinates)
    {
        var locals = _faker.Make(_faker.Random.Int(1, 40), DrawLocalPosition);
        var chunk = _world.PlaceBlock(ToWorld(coordinates.X, coordinates.Z, locals[0]), OccupancyWorld.Stone);
        foreach (var local in locals.Skip(1))
        {
            _world.PlaceBlock(ToWorld(coordinates.X, coordinates.Z, local), OccupancyWorld.Stone);
        }

        return chunk;
    }

    private GridPosition DrawLocalPosition() => new(_faker.Random.Int(0, ChunkSize - 1), _faker.Random.Int(0, ChunkHeight - 1), _faker.Random.Int(0, ChunkSize - 1));

    private static GridPosition ToWorld(int chunkX, int chunkZ, GridPosition local) => new((chunkX * ChunkSize) + local.X, local.Y, (chunkZ * ChunkSize) + local.Z);
}
