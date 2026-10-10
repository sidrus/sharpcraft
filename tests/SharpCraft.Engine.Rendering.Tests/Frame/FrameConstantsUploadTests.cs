using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.Temporal;
using SharpCraft.Engine.Rhi;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Engine.Rendering.Tests.Frame;

public class FrameConstantsUploadTests
{
    private const uint IblFlag = 1;
    private const float RoundTripTolerance = 1e-2f;
    private const float ScaleTolerance = 1e-6f;

    private readonly Faker _faker = new();

    [Fact]
    public void Create_WhenTheFrameHasNoShadows_ShouldLeaveReceiversFullyLit()
    {
        var constants = CreateConstants(CreateContext(_faker.Random.Bool()), new FrameLighting(null, null, null, null, 0));

        constants.CascadeCount.Should().Be(0);
        constants.ShadowMapIndex.Should().Be(0);
    }

    [Fact]
    public void Create_WhenIblMapsAreSetAndEnabled_ShouldSetTheIblFlag()
    {
        var constants = CreateConstants(CreateContext(true), new FrameLighting(null, CreateIblMaps(), null, null, 0));

        constants.LightingFlags.Should().Be(IblFlag);
    }

    [Fact]
    public void Create_WhenIblIsDisabled_ShouldClearTheIblFlag()
    {
        var constants = CreateConstants(CreateContext(false), new FrameLighting(null, CreateIblMaps(), null, null, 0));

        constants.LightingFlags.Should().Be(0);
    }

    [Fact]
    public void Create_WhenTheFrameHasNoIblMaps_ShouldClearTheIblFlag()
    {
        var constants = CreateConstants(CreateContext(true), new FrameLighting(null, null, null, null, 0));

        constants.LightingFlags.Should().Be(0);
    }

    [Fact]
    public void Create_WhenIblMapsAreSetAndEnabled_ShouldScaleTheIblByThePreExposureOverTheBakedPreExposure()
    {
        var preExposure = _faker.Random.Float(1e-5f, 1.0f);
        var bakedPreExposure = _faker.Random.Float(1e-5f, 1.0f);

        var constants = CreateConstants(CreateContext(true, preExposure), new FrameLighting(null, CreateIblMaps(bakedPreExposure), null, null, 0));

        var expected = preExposure / bakedPreExposure;
        constants.IblExposureScale.Should().BeApproximately(expected, expected * ScaleTolerance);
    }

    [Fact]
    public void Create_WhenIblIsDisabled_ShouldClearTheIblExposureScale()
    {
        var constants = CreateConstants(CreateContext(false), new FrameLighting(null, CreateIblMaps(_faker.Random.Float(1e-5f, 1.0f)), null, null, 0));

        constants.IblExposureScale.Should().Be(0.0f);
    }

    [Fact]
    public void Create_WhenTheFrameHasNoIblMaps_ShouldClearTheIblExposureScale()
    {
        var constants = CreateConstants(CreateContext(true), new FrameLighting(null, null, null, null, 0));

        constants.IblExposureScale.Should().Be(0.0f);
    }

    [Fact]
    public void Create_WhenNoBakeIsScheduledYet_ShouldClearTheIblExposureScale()
    {
        var constants = CreateConstants(CreateContext(true), new FrameLighting(null, CreateIblMaps(0.0f), null, null, 0));

        constants.IblExposureScale.Should().Be(0.0f);
    }

    [Fact]
    public void Create_WhenGivenAJitteredViewProjection_ShouldWriteItAndItsInverse()
    {
        var context = CreateContext(_faker.Random.Bool());
        var camera = context.Camera;
        var offset = TemporalJitter.CalculateOffset(_faker.Random.Int(0, 7), camera.ScreenWidth, camera.ScreenHeight);
        var viewProjection = camera.View * TemporalJitter.Apply(camera.Projection, offset);
        var world = camera.CameraPosition + new Vector3(_faker.Random.Float(-1.0f, 1.0f), _faker.Random.Float(-1.0f, 1.0f), _faker.Random.Float(1.0f, 50.0f));
        var frameCamera = new FrameCamera(viewProjection, camera.ViewProjection, camera.ViewProjection, offset, 1.0f);

        var constants = FrameConstantsUpload.Create(context, new FrameLighting(null, null, null, null, 0), frameCamera);

        var clip = Vector4.Transform(new Vector4(world, 1.0f), constants.ViewProjection);
        var restored = Vector4.Transform(clip, constants.InverseViewProjection);
        constants.ViewProjection.Should().Be(camera.View * TemporalJitter.Apply(camera.Projection, offset));
        (restored.X / restored.W).Should().BeApproximately(world.X, RoundTripTolerance);
        (restored.Y / restored.W).Should().BeApproximately(world.Y, RoundTripTolerance);
        (restored.Z / restored.W).Should().BeApproximately(world.Z, RoundTripTolerance);
    }

    [Fact]
    public void Create_WhenOccupancyIsSetAndSkyVisibilityIsOn_ShouldWriteTheViewAndEveryLevel()
    {
        var occupancy = CreateOccupancy();

        var constants = CreateConstants(CreateSkyVisibilityContext(true), new FrameLighting(null, null, null, occupancy, 0));

        constants.OccupancyIndex.Should().Be(occupancy.View.Value);
        constants.OccupancyLevelCount.Should().Be(3);
        new[] { constants.OccupancyLevel0, constants.OccupancyLevel1, constants.OccupancyLevel2 }.Should().Equal(occupancy.Levels);
    }

    [Fact]
    public void Create_WhenTheFrameHasNoOccupancy_ShouldClearTheOccupancyLevelCount()
    {
        var constants = CreateConstants(CreateSkyVisibilityContext(true), new FrameLighting(null, null, null, null, 0));

        constants.OccupancyLevelCount.Should().Be(0);
    }

    [Fact]
    public void Create_WhenTaaIsOn_ShouldWriteTheFrameIndex()
    {
        var frameIndex = _faker.Random.Int(1, int.MaxValue);

        var constants = CreateConstants(CreateTaaContext(true), new FrameLighting(null, null, null, null, frameIndex));

        constants.FrameIndex.Should().Be((uint)frameIndex);
    }

    [Fact]
    public void Create_WhenTaaIsOff_ShouldClearTheFrameIndex()
    {
        var constants = CreateConstants(CreateTaaContext(false), new FrameLighting(null, null, null, null, _faker.Random.Int(1, int.MaxValue)));

        constants.FrameIndex.Should().Be(0);
    }

    private static FrameConstants CreateConstants(RenderContext context, FrameLighting lighting) =>
        FrameConstantsUpload.Create(context, lighting, FrameCamera.Create(context.Camera, 0, false, null));

    private RenderContext CreateContext(bool useIbl)
    {
        var position = new Vector3(_faker.Random.Float(-100.0f, 100.0f), _faker.Random.Float(0.0f, 100.0f), _faker.Random.Float(-100.0f, 100.0f));
        var width = _faker.Random.Int(64, 1920);
        var height = _faker.Random.Int(64, 1080);
        var context = RenderContextBuilder.Build(
            view: Matrix4x4.CreateLookAt(position, position + Vector3.UnitZ, Vector3.UnitY),
            projection: ReversedZ.InfinitePerspective(float.DegreesToRadians(_faker.Random.Float(40.0f, 100.0f)), (float)width / height, 0.1f),
            cameraPosition: position,
            fogColor: Vector3.One,
            viewDistance: _faker.Random.Float(16.0f, 512.0f),
            screenWidth: width,
            screenHeight: height,
            sun: new DirectionalLightData(-Vector3.UnitY, Vector3.One, _faker.Random.Float(1.0f, 100000.0f)),
            pointLights: [],
            isUnderwater: false,
            time: _faker.Random.Float(0.0f, 1000.0f),
            settings: new GraphicsSettings(),
            atmosphereRayleigh: 1.0f,
            atmosphereMie: 1.0f,
            atmosphereOzone: 1.0f,
            atmosphereMieG: 0.8f,
            adaptedExposure: null);
        return context with { Effects = context.Effects with { UseIbl = useIbl } };
    }

    private RenderContext CreateContext(bool useIbl, float preExposure)
    {
        var context = CreateContext(useIbl);
        return context with { Lighting = context.Lighting with { PreExposure = preExposure } };
    }

    private RenderContext CreateSkyVisibilityContext(bool useSkyVisibility)
    {
        var context = CreateContext(_faker.Random.Bool());
        return context with { Effects = context.Effects with { UseSkyVisibility = useSkyVisibility } };
    }

    private RenderContext CreateTaaContext(bool useTaa)
    {
        var context = CreateContext(_faker.Random.Bool());
        return context with { Effects = context.Effects with { UseTaa = useTaa } };
    }

    private OccupancyLighting CreateOccupancy() => new(CreateIndex(), [CreateLevel(), CreateLevel(), CreateLevel()]);

    private Vector4 CreateLevel() => new(_faker.Random.Int(-4096, 4096), _faker.Random.Int(-64, 256), _faker.Random.Int(-4096, 4096), _faker.Random.Int(0, 320));

    private IblMaps CreateIblMaps() => CreateIblMaps(_faker.Random.Float(1e-5f, 1.0f));

    private IblMaps CreateIblMaps(float bakedPreExposure) => new(CreateIndex(), CreateIndex(), CreateIndex(), _faker.Random.Int(1, 12), bakedPreExposure);

    private BindlessIndex CreateIndex() => new(_faker.Random.UInt(1, 262143));
}
