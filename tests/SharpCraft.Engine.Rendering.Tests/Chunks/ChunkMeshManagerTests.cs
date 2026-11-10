using System.Diagnostics;
using AwesomeAssertions;
using Bogus;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Jobs;
using SharpCraft.Engine.Rendering.Chunks;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Rendering.Tests.Chunks;

public sealed class ChunkMeshManagerTests : IDisposable
{
    private const int IndicesPerIsolatedBlock = 6 * 6;

    private static readonly TimeSpan _meshingTimeout = TimeSpan.FromSeconds(10);
    private static readonly ResourceLocation _stone = new("test", "stone");

    private readonly Faker _faker = new();
    private readonly World _world;
    private readonly JobScheduler _jobs;
    private readonly ChunkMeshManager _manager;

    public ChunkMeshManagerTests()
    {
        var blocks = new BlockRegistry();
        blocks.Register(_stone, new BlockDefinition(_stone, "Stone"));
        _jobs = new JobScheduler(_faker.Random.Int(1, 4));
        _world = new World(Substitute.For<IWorldGenerator>(), 0, blocks, _jobs);
        _manager = new ChunkMeshManager(_world, (_, _, _) => { }, _jobs, NullLogger<ChunkMeshManager>.Instance);
    }

    [Fact]
    public void TryGetCompleted_WhenADirtyLoadedChunkIsEnqueued_ShouldReturnItMeshed()
    {
        _world.SetBlock(_faker.Random.Int(-64, 64), _faker.Random.Int(0, Chunk.Height - 1), _faker.Random.Int(-64, 64), _stone);
        var chunk = _world.GetLoadedChunks().Single();

        _manager.Enqueue(chunk);
        var completed = WaitForCompleted();

        completed.Should().BeSameAs(chunk);
        chunk.OpaqueMesh.Indices.Should().HaveCount(IndicesPerIsolatedBlock);
    }

    public void Dispose()
    {
        _jobs.Dispose();
        foreach (var chunk in _world.GetLoadedChunks())
        {
            chunk.Dispose();
        }
    }

    private IChunk WaitForCompleted()
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < _meshingTimeout)
        {
            if (_manager.TryGetCompleted(out var chunk) && chunk is not null)
            {
                return chunk;
            }

            Thread.Sleep(1);
        }

        throw new TimeoutException($"No chunk was meshed within {_meshingTimeout}.");
    }
}
