using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Jobs;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;
using SharpCraft.TestSupport;
using SharpCraft.TestSupport.Universe;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Tests.Universe;

public sealed class WorldCommandQueueTests : IDisposable
{
    private static readonly ResourceLocation _stone = new("sharpcraft", "stone");
    private static readonly ResourceLocation _dirt = new("sharpcraft", "dirt");

    private const int ChangesPerStep = 2;

    private readonly JobScheduler _jobs = new(1);
    private readonly BlockRegistry _blocks = new();
    private readonly World _world;
    private readonly Faker _faker;

    public WorldCommandQueueTests(ITestOutputHelper output)
    {
        _faker = new TestSeed(output).CreateFaker();
        _blocks.Register(_stone, new BlockDefinition(_stone, _faker.Commerce.ProductName()));
        _blocks.Register(_dirt, new BlockDefinition(_dirt, _faker.Commerce.ProductName()));
        _world = new World(new EmptyWorldGenerator(), _faker.Random.Long(), _blocks, _jobs);
        _world.Generate(1);
    }

    public void Dispose()
    {
        _jobs.Dispose();
    }

    [Fact]
    public void ApplyPending_WithPlacedBlock_ShouldPutBlockInWorld()
    {
        var queue = new WorldCommandQueue(_blocks, ChangesPerStep);
        var position = BlockPositionFakes.GenerateLoadedPosition(_faker);
        queue.PlaceBlock(position, _stone);

        queue.ApplyPending(_world);

        ReadBlockId(position).Should().Be(_blocks.GetId(_stone));
    }

    [Fact]
    public void ApplyPending_WithRemovedBlock_ShouldClearPositionToAir()
    {
        var queue = new WorldCommandQueue(_blocks, ChangesPerStep);
        var position = BlockPositionFakes.GenerateLoadedPosition(_faker);
        _world.SetBlock(position.X, position.Y, position.Z, _stone);
        queue.RemoveBlock(position);

        queue.ApplyPending(_world);

        ReadBlockId(position).Should().Be(Block.Air.Id);
    }

    [Fact]
    public void PlaceBlock_WithUnregisteredBlock_ShouldThrowArgumentException()
    {
        var queue = new WorldCommandQueue(_blocks, ChangesPerStep);
        var position = BlockPositionFakes.GenerateLoadedPosition(_faker);
        var unregistered = new ResourceLocation("sharpcraft", "unregistered");

        var place = () => queue.PlaceBlock(position, unregistered);

        place.Should().Throw<ArgumentException>().Which.ParamName.Should().Be("blockId");
    }

    [Fact]
    public void ApplyPending_WithUnloadedChunk_ShouldDropTheChangeWithoutLoadingIt()
    {
        var queue = new WorldCommandQueue(_blocks, ChangesPerStep);
        var loadedChunkCount = _world.GetLoadedChunks().Count();
        queue.PlaceBlock(new BlockPosition(32, 64, 0), _stone);

        queue.ApplyPending(_world);

        _world.GetLoadedChunks().Should().HaveCount(loadedChunkCount);
    }

    [Fact]
    public void ApplyPending_WithMoreChangesThanTheLimit_ShouldLeaveTheRestForTheNextStep()
    {
        var queue = new WorldCommandQueue(_blocks, ChangesPerStep);
        var position = BlockPositionFakes.GenerateLoadedPosition(_faker);
        queue.PlaceBlock(position, _dirt);
        queue.PlaceBlock(position, _stone);
        queue.RemoveBlock(position);

        queue.ApplyPending(_world);

        ReadBlockId(position).Should().Be(_blocks.GetId(_stone));
    }

    [Fact]
    public void PlaceBlock_FromManyThreads_ShouldKeepEveryChange()
    {
        var positions = Enumerable.Range(0, 16 * 16 * 64)
            .Select(index => new BlockPosition(index % 16, index / 256, index / 16 % 16))
            .ToArray();
        var queue = new WorldCommandQueue(_blocks, positions.Length);

        Parallel.ForEach(positions, position => queue.PlaceBlock(position, _stone));
        queue.ApplyPending(_world);

        positions.Select(ReadBlockId).Should().AllBeEquivalentTo(_blocks.GetId(_stone));
    }

    [Fact]
    public void ApplyPending_CalledAgainAfterReachingTheLimit_ShouldApplyTheRest()
    {
        var queue = new WorldCommandQueue(_blocks, ChangesPerStep);
        var position = BlockPositionFakes.GenerateLoadedPosition(_faker);
        queue.RemoveBlock(position);
        queue.PlaceBlock(position, _dirt);
        queue.PlaceBlock(position, _stone);
        queue.ApplyPending(_world);

        queue.ApplyPending(_world);

        ReadBlockId(position).Should().Be(_blocks.GetId(_stone));
    }

    private ushort ReadBlockId(BlockPosition position) => _world.GetBlock(position.X, position.Y, position.Z).Id;
}