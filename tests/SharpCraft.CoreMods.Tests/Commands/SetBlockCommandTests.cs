using AwesomeAssertions;
using SharpCraft.Engine;
using SharpCraft.Engine.Jobs;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;
using SharpCraft.TestSupport;
using SharpCraft.TestSupport.Universe;
using Xunit.Abstractions;

namespace SharpCraft.CoreMods.Tests.Commands;

public sealed class SetBlockCommandTests : IDisposable
{
    private static readonly ResourceLocation _stone = new("sharpcraft", "stone");

    private readonly JobScheduler _jobs = new(1);
    private readonly SharpCraftSdk _sdk = SdkFactory.CreateSdk();
    private readonly World _world;
    private readonly BlockPosition _position;

    public SetBlockCommandTests(ITestOutputHelper output)
    {
        var faker = new TestSeed(output).CreateFaker();
        _position = BlockPositionFakes.GenerateLoadedPosition(faker);
        new CoreMod(_sdk) { BaseDirectory = AppContext.BaseDirectory }.OnEnable();
        _world = new World(new EmptyWorldGenerator(), faker.Random.Long(), _sdk.Blocks, _jobs);
        _world.Generate(1);
    }

    public void Dispose()
    {
        _jobs.Dispose();
    }

    [Fact]
    public void SetBlock_WithRegisteredBlock_ShouldPlaceItAtThePosition()
    {
        ExecuteSetBlock("sharpcraft:stone");

        ReadBlockId().Should().Be(_sdk.Blocks.GetId(_stone));
    }

    [Fact]
    public void SetBlock_WithAir_ShouldClearThePosition()
    {
        _world.SetBlock(_position.X, _position.Y, _position.Z, _stone);

        ExecuteSetBlock("sharpcraft:air");

        ReadBlockId().Should().Be(Block.Air.Id);
    }

    [Fact]
    public void SetBlock_WithUnregisteredBlock_ShouldReportItInsteadOfFailing()
    {
        var command = $"/setblock {_position.X} {_position.Y} {_position.Z} sharpcraft:unregistered";

        var handled = _sdk.Commands.ExecuteCommand(command);

        handled.Should().Be(true);
    }

    [Fact]
    public void SetBlock_TypedByAPlayer_ShouldCreditThePlayer()
    {
        var player = new StubPlayer();
        var sources = new List<ChangeSource>();
        _world.BlockChanged += transition => sources.Add(transition.Source);

        ExecuteSetBlock("sharpcraft:stone", player);

        sources.Should().Equal(new PlayerSource(player));
    }

    private void ExecuteSetBlock(string block, IPlayer? player = null)
    {
        _sdk.Commands.ExecuteCommand($"/setblock {_position.X} {_position.Y} {_position.Z} {block}", player);
        if (_sdk.WorldCommands is WorldCommandQueue queue)
        {
            queue.ApplyPending(_world);
        }
    }

    private ushort ReadBlockId() => _world.GetBlock(_position.X, _position.Y, _position.Z).Id;
}