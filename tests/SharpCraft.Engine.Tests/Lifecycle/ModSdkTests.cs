using AwesomeAssertions;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Jobs;
using SharpCraft.Engine.Lifecycle;
using SharpCraft.Engine.UI;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;
using SharpCraft.TestSupport;
using SharpCraft.TestSupport.Universe;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Tests.Lifecycle;

public sealed class ModSdkTests : IDisposable
{
    private static readonly ResourceLocation _stone = new("sharpcraft", "stone");

    private readonly JobScheduler _jobs = new(1);
    private readonly HudRegistry _huds = new();
    private readonly WorldCommandQueue _worldCommands;
    private readonly World _world;
    private readonly ModSdk _modSdk;
    private readonly BlockPosition _position;
    private readonly string _modId;
    private readonly List<object> _published = [];

    public ModSdkTests(ITestOutputHelper output)
    {
        var faker = new TestSeed(output).CreateFaker();
        _modId = faker.Lorem.Slug();
        _position = BlockPositionFakes.GenerateLoadedPosition(faker);

        var blocks = new BlockRegistry();
        blocks.Register(_stone, new BlockDefinition(_stone, faker.Commerce.ProductName()));
        var host = SdkFactory.CreateSdk(blocks, _huds);
        host.Channels.GetChannel(WorldChannels.Blocks).Subscribe<BlockPlaced>(_published.Add);
        host.Channels.GetChannel(WorldChannels.Blocks).Subscribe<BlockRemoved>(_published.Add);

        _worldCommands = new WorldCommandQueue(blocks, 1);
        _modSdk = new ModSdk(_modId, host, _worldCommands, _huds);
        _world = new World(new EmptyWorldGenerator(), faker.Random.Long(), blocks, _jobs);
        _world.Generate(1);
        _world.BlockChanged += new BlockEventPublisher(blocks, host.Channels).PublishTransition;
    }

    public void Dispose()
    {
        _jobs.Dispose();
    }

    [Fact]
    public void PlaceBlock_FromAMod_ShouldPublishThatModAsTheSource()
    {
        _modSdk.WorldCommands.PlaceBlock(_position, _stone);

        _worldCommands.ApplyPending(_world);

        _published.Should().Equal(new BlockPlaced(_position, _stone, new ModSource(_modId)));
    }

    [Fact]
    public void RemoveBlock_RequestedByAPlayer_ShouldPublishTheModAndThePlayer()
    {
        var player = new StubPlayer();
        _world.SetBlock(_position.X, _position.Y, _position.Z, _stone);
        _published.Clear();
        _modSdk.WorldCommands.RemoveBlock(_position, player);

        _worldCommands.ApplyPending(_world);

        _published.Should().Equal(new BlockRemoved(_position, _stone, new ModSource(_modId, player)));
    }

    [Fact]
    public void RegisterHud_FromAMod_ShouldGiveTheHudThatModsSdk()
    {
        var hud = new StubHud();

        _modSdk.Huds.RegisterHud(hud);

        _huds.FindOwner(hud).Should().BeSameAs(_modSdk);
    }
}