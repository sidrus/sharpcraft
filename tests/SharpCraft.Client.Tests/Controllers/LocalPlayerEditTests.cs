using AwesomeAssertions;
using NSubstitute;
using SharpCraft.Client.Controllers;
using SharpCraft.Client.Gameplay;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Jobs;
using SharpCraft.Engine.Physics;
using SharpCraft.Engine.Rendering.Cameras;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Input;
using SharpCraft.Sdk.Physics;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;
using SharpCraft.TestSupport.Universe;
using System.Numerics;

namespace SharpCraft.Client.Tests.Controllers;

public sealed class LocalPlayerEditTests : IDisposable
{
    private static readonly ResourceLocation _stone = new("sharpcraft", "stone");
    private static readonly Vector3 _feet = new(0.5f, 64f, 0.5f);

    private readonly JobScheduler _jobs = new(1);
    private readonly World _world;
    private readonly LocalPlayerController _player;
    private readonly List<ChangeSource> _sources = [];

    public LocalPlayerEditTests()
    {
        var blocks = new BlockRegistry();
        blocks.Register(_stone, new BlockDefinition(_stone, "Stone"));
        _world = new World(new EmptyWorldGenerator(), 0, blocks, _jobs);
        _world.Generate(1);
        _world.SetBlock(0, 65, -3, _stone);
        _world.BlockChanged += transition => _sources.Add(transition.Source);

        var camera = Substitute.For<ICamera>();
        camera.Position.Returns(new Vector3(0.5f, 65.5f, 0.5f));
        camera.Forward.Returns(-Vector3.UnitZ);
        var entity = new PhysicsEntity(new Transform { Position = _feet }, new PhysicsSystem(_world));
        _player = new LocalPlayerController(entity, camera, _world, Substitute.For<IInputProvider>(), blocks, new Hotbar([_stone]));
    }

    public void Dispose()
    {
        _jobs.Dispose();
    }

    [Fact]
    public void BreakBlock_WithBlockInReach_ShouldCreditThePlayer()
    {
        _player.BreakBlock();

        _sources.Should().Equal(new PlayerSource(_player));
    }

    [Fact]
    public void PlaceBlock_WithBlockInReach_ShouldCreditThePlayer()
    {
        _player.PlaceBlock();

        _sources.Should().Equal(new PlayerSource(_player));
    }
}