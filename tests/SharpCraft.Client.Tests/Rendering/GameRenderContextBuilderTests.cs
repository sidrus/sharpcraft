using AwesomeAssertions;
using Bogus;
using NSubstitute;
using SharpCraft.Client.Rendering;
using SharpCraft.Client.UI;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Rendering.Cameras;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Physics;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.UI;
using SharpCraft.Sdk.Universe;
using Silk.NET.Maths;
using System.Numerics;

namespace SharpCraft.Client.Tests.Rendering;

public class GameRenderContextBuilderTests
{
    private static readonly ResourceLocation _water = new("sharpcraft", "water");

    private readonly Faker _faker = new();
    private readonly ISharpCraftSdk _sdk = Substitute.For<ISharpCraftSdk>();
    private readonly World _world;

    public GameRenderContextBuilderTests()
    {
        var blocks = new BlockRegistry();
        blocks.Register(_water, new BlockDefinition(_water, "Water", Flags: BlockFlags.Transparent | BlockFlags.Fluid,
            Fluid: new FluidProperties(1000f, 0.15f, -2f, 2f, 4f, 0.8f, -2f, 0.5f)));
        _world = new World(Substitute.For<IWorldGenerator>(), 0, blocks);
        _sdk.Lighting.Returns(new LightingSystem());
        _sdk.GraphicsSettings.Returns(new GraphicsSettings());
    }

    [Fact]
    public void Build_WhenCameraIsInsideFluid_ShouldUseTheUnderwaterFogRange()
    {
        var block = NextBlockPosition();
        _world.SetBlock(block.X, block.Y, block.Z, _water);
        var camera = StubCamera(new Vector3(block.X + 0.5f, block.Y + 0.5f, block.Z + 0.5f));

        var context = new GameRenderContextBuilder(_world, _sdk).Build(CreateFrame(camera, 1f), NextScreenSize());

        context.Fog.FogFar.Should().Be(20f);
    }

    [Fact]
    public void Build_WithScreenSize_ShouldSizeTheCameraAndProjectionToIt()
    {
        var size = NextScreenSize();
        var projection = NextMatrix();
        var camera = StubCamera(Vector3.Zero);
        camera.GetProjectionMatrix((float)size.X / size.Y).Returns(projection);

        var context = new GameRenderContextBuilder(_world, _sdk).Build(CreateFrame(camera, 1f), size);

        context.Camera.Should().Be(context.Camera with { Projection = projection, ScreenWidth = size.X, ScreenHeight = size.Y });
    }

    [Fact]
    public void Build_WhenCameraIsFirstPerson_ShouldPlaceTheCameraAtTheInterpolatedPosition()
    {
        var entity = Substitute.For<IPhysicsEntity>();
        var previous = NextVector();
        var current = NextVector();
        var offset = NextVector();
        entity.PreviousPosition.Returns(previous);
        entity.Position.Returns(current);
        var alpha = _faker.Random.Float();

        var context = new GameRenderContextBuilder(_world, _sdk).Build(CreateFrame(new FirstPersonCamera(entity, offset), alpha), NextScreenSize());

        context.Camera.CameraPosition.Should().Be(Vector3.Lerp(previous, current, alpha) + offset);
    }

    private GameFrame CreateFrame(ICamera camera, float alpha) =>
        new(camera, alpha, _faker.Random.Double(), new HudContext(null, null, _sdk, [], null));

    private static ICamera StubCamera(Vector3 position)
    {
        var camera = Substitute.For<ICamera>();
        camera.Position.Returns(position);
        return camera;
    }

    private (int X, int Y, int Z) NextBlockPosition() =>
        (_faker.Random.Int(-100, 100), _faker.Random.Int(1, 200), _faker.Random.Int(-100, 100));

    private Vector2D<int> NextScreenSize() => new(_faker.Random.Int(1, 4096), _faker.Random.Int(1, 4096));

    private Vector3 NextVector() => new(_faker.Random.Float(-100, 100), _faker.Random.Float(-100, 100), _faker.Random.Float(-100, 100));

    private Matrix4x4 NextMatrix() => new(
        _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(),
        _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(),
        _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(),
        _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float());
}
