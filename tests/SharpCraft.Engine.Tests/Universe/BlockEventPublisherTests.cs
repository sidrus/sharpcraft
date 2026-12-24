using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Jobs;
using SharpCraft.Engine.Messaging;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;
using SharpCraft.TestSupport;
using SharpCraft.TestSupport.Universe;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Tests.Universe;

public sealed class BlockEventPublisherTests : IDisposable
{
    private static readonly ResourceLocation _stone = new("sharpcraft", "stone");
    private static readonly ResourceLocation _dirt = new("sharpcraft", "dirt");

    private readonly JobScheduler _jobs = new(1);
    private readonly World _world;
    private readonly BlockPosition _position;
    private readonly List<object> _published = [];

    public BlockEventPublisherTests(ITestOutputHelper output)
    {
        var faker = new TestSeed(output).CreateFaker();
        _position = BlockPositionFakes.GenerateLoadedPosition(faker);

        var blocks = new BlockRegistry();
        blocks.Register(_stone, new BlockDefinition(_stone, faker.Commerce.ProductName()));
        blocks.Register(_dirt, new BlockDefinition(_dirt, faker.Commerce.ProductName()));

        var channels = new ChannelManager(NullLoggerFactory.Instance);
        var channel = channels.GetChannel(WorldChannels.Blocks);
        channel.Subscribe<BlockPlaced>(_published.Add);
        channel.Subscribe<BlockRemoved>(_published.Add);

        _world = new World(new EmptyWorldGenerator(), faker.Random.Long(), blocks, _jobs);
        _world.Generate(1);
        _world.BlockChanged += new BlockEventPublisher(blocks, channels).PublishTransition;
    }

    public void Dispose()
    {
        _jobs.Dispose();
    }

    [Fact]
    public void SetBlock_InEmptySpace_ShouldPublishBlockPlaced()
    {
        SetBlock(_stone);

        _published.Should().Equal(new BlockPlaced(_position, _stone, new GameSource()));
    }

    [Fact]
    public void RemoveBlock_WithBlockPresent_ShouldPublishBlockRemoved()
    {
        SetBlock(_stone);
        _published.Clear();

        RemoveBlock();

        _published.Should().Equal(new BlockRemoved(_position, _stone, new GameSource()));
    }

    [Fact]
    public void SetBlock_OverAnotherBlock_ShouldPublishRemovalBeforePlacement()
    {
        SetBlock(_stone);
        _published.Clear();

        SetBlock(_dirt);

        _published.Should().Equal(new BlockRemoved(_position, _stone, new GameSource()), new BlockPlaced(_position, _dirt, new GameSource()));
    }

    [Fact]
    public void SetBlock_WithTheSameBlock_ShouldPublishNothing()
    {
        SetBlock(_stone);
        _published.Clear();

        SetBlock(_stone);

        _published.Should().BeEmpty();
    }

    private void SetBlock(ResourceLocation blockId) => _world.SetBlock(_position.X, _position.Y, _position.Z, blockId);

    private void RemoveBlock() => _world.RemoveBlock(_position.X, _position.Y, _position.Z);
}