using AwesomeAssertions;
using Bogus;
using NSubstitute;
using SharpCraft.Sdk.Jobs;
using SharpCraft.Client.Rendering;
using SharpCraft.Client.UI;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Physics;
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
        _world = new World(Substitute.For<IWorldGenerator>(), 0, blocks, Substitute.For<IJobScheduler>());
        _sdk.Lighting.Returns(new LightingSystem());
        _sdk.GraphicsSettings.Returns(new GraphicsSettings());
    }

    [Fact]
    public void Build_WhenCameraIsInsideFluid_ShouldUseTheUnderwaterFogRange()
    {
        var block = NextBlockPosition();
        _world.SetBlock(block.X, block.Y, block.Z, _water);
        var camera = CreateCameraAt(new Vector3(block.X + 0.5f, block.Y + 0.5f, block.Z + 0.5f));

        var context = new GameRenderContextBuilder(_world, _sdk).Build(CreateFrame(camera, 1f), NextScreenSize(), null);

        context.Fog.FogFar.Should().Be(20f);
    }

    [Fact]
    public void Build_WithScreenSize_ShouldSizeTheCameraAndProjectionToIt()
    {
        var size = NextScreenSize();
        var camera = CreateCameraAt(NextVector());
        camera.Zoom = _faker.Random.Float(30f, 110f);

        var context = new GameRenderContextBuilder(_world, _sdk).Build(CreateFrame(camera, 1f), size, null);

        context.Camera.Should().Be(context.Camera with { Projection = camera.GetProjectionMatrix((float)size.X / size.Y), ScreenWidth = size.X, ScreenHeight = size.Y });
    }

    [Fact]
    public void Build_WhenCameraIsFirstPerson_ShouldPlaceTheCameraAtTheInterpolatedPosition()
    {
        var entity = new PhysicsEntity(new Transform { Position = NextVector() }, new PhysicsSystem(_world));
        entity.Velocity = NextVector();
        entity.Update(1f);
        var offset = NextVector();
        var alpha = _faker.Random.Float();

        var context = new GameRenderContextBuilder(_world, _sdk).Build(CreateFrame(new FirstPersonCamera(entity, offset), alpha), NextScreenSize(), null);

        context.Camera.CameraPosition.Should().Be(Vector3.Lerp(entity.PreviousPosition, entity.Position, alpha) + offset);
    }

    [Fact]
    public void Build_WhenGivenAnAdaptedExposure_ShouldPreExposeTheSunByIt()
    {
        var lighting = new LightingSystem();
        lighting.Sun.IlluminanceLux = _faker.Random.Float(1f, 120000f);
        _sdk.Lighting.Returns(lighting);
        var adaptedExposure = _faker.Random.Float(1e-5f, 50f);

        var context = new GameRenderContextBuilder(_world, _sdk).Build(CreateFrame(CreateCameraAt(NextVector()), 1f), NextScreenSize(), adaptedExposure);

        context.Lighting.Sun.Should().Be(new DirectionalLightData(lighting.Sun.Direction, lighting.Sun.Color, lighting.Sun.IlluminanceLux * adaptedExposure));
    }

    private GameFrame CreateFrame(ICamera camera, float alpha) =>
        new(camera, alpha, _faker.Random.Double(), new HudContext(null, null, _sdk, [], null));

    private FirstPersonCamera CreateCameraAt(Vector3 position) =>
        new(new PhysicsEntity(new Transform { Position = position }, new PhysicsSystem(_world)), Vector3.Zero);

    private (int X, int Y, int Z) NextBlockPosition() =>
        (_faker.Random.Int(-100, 100), _faker.Random.Int(1, 200), _faker.Random.Int(-100, 100));

    private Vector2D<int> NextScreenSize() => new(_faker.Random.Int(1, 4096), _faker.Random.Int(1, 4096));

    private Vector3 NextVector() => new(_faker.Random.Float(-100, 100), _faker.Random.Float(-100, 100), _faker.Random.Float(-100, 100));
}
