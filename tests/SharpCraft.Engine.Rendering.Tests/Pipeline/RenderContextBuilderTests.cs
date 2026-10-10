using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Engine.Rendering.Tests.Pipeline;

public class RenderContextBuilderTests
{
    private static readonly Vector3 _noonSunDirection = new(0.0f, -1.0f, 0.0f);
    private static readonly Vector3 _horizonSunDirection = new(-1.0f, 0.0f, 0.0f);

    private const float NoonIlluminanceLux = 103761.0f;

    [Fact]
    public void Build_WhenSunIsAtNoon_ShouldSetPreExposureFromTheDaylightModel()
    {
        var context = Build(NoonSun());

        context.Lighting.PreExposure.Should()
            .BeApproximately(DaylightModel.PreExposure(float.DegreesToRadians(90.0f)), 1e-9f);
    }

    [Fact]
    public void Build_WhenSunSitsOnTheHorizon_ShouldSetPreExposureFromTheDaylightModel()
    {
        var sun = new DirectionalLightData(_horizonSunDirection, Vector3.One, IlluminanceLux: 44.7f);

        var context = Build(sun);

        context.Lighting.PreExposure.Should().BeApproximately(DaylightModel.PreExposure(0.0f), 1e-6f);
    }

    [Fact]
    public void Build_WhenSunIsBelowTheHorizon_ShouldRaisePreExposureAboveItsMiddayValue()
    {
        var night = Build(new DirectionalLightData(new Vector3(0.0f, 1.0f, 0.0f), Vector3.One, IlluminanceLux: 0.0f));

        var noon = Build(NoonSun());

        night.Lighting.PreExposure.Should().BeGreaterThan(noon.Lighting.PreExposure);
    }

    [Fact]
    public void Build_WhenSunIsAtNoon_ShouldPreExposeTheSunIlluminance()
    {
        var context = Build(NoonSun());

        context.Lighting.Sun?.IlluminanceLux.Should()
            .BeApproximately(NoonIlluminanceLux * context.Lighting.PreExposure, 1e-4f);
    }

    [Fact]
    public void Build_WhenSunIsAtNoon_ShouldKeepThePreExposedSunInsideHalfPrecision()
    {
        var context = Build(NoonSun());

        var diskLuminance = Photometry.SunDiskLuminance(context.Lighting.Sun?.IlluminanceLux ?? 0.0f);

        diskLuminance.Should().BeInRange(1.0f, Photometry.HalfPrecisionMaxValue);
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(2.0f)]
    [InlineData(5.0f)]
    [InlineData(7.5f)]
    [InlineData(15.0f)]
    [InlineData(30.0f)]
    [InlineData(60.0f)]
    [InlineData(90.0f)]
    public void Build_AtAnySunElevation_ShouldKeepThePreExposedSunDiskInsideHalfPrecision(float elevationDegrees)
    {
        var context = Build(SunAtElevation(elevationDegrees));

        var diskLuminance = Photometry.SunDiskLuminance(context.Lighting.Sun?.IlluminanceLux ?? 0.0f);

        diskLuminance.Should().BeLessThanOrEqualTo(Photometry.HalfPrecisionMaxValue);
    }

    [Fact]
    public void Build_WhenPointLightsArePresent_ShouldPreExposeTheirLuminousFlux()
    {
        var faker = new Faker();
        var flux = faker.Random.Float(50.0f, 1600.0f);
        var lights = new[] { new PointLightData(Vector3.Zero, Vector3.One, flux, faker.Random.Float(1.0f, 20.0f)) };

        var context = Build(NoonSun(), lights);

        context.Lighting.PointLights?[0].LuminousFlux.Should()
            .BeApproximately(flux * context.Lighting.PreExposure, 1e-4f);
    }

    [Fact]
    public void Build_WhenFogIsVisible_ShouldPreExposeTheFogColor()
    {
        var context = Build(NoonSun(), fogColor: new Vector3(5000.0f, 6000.0f, 8000.0f));

        context.Fog.FogColor.X.Should().BeApproximately(5000.0f * context.Lighting.PreExposure, 1e-4f);
    }

    [Fact]
    public void Build_WhenSunDescends_ShouldHoldThePreExposedSunNearlyConstant()
    {
        var noon = Build(NoonSun());
        var lowElevation = float.DegreesToRadians(10.0f);
        var lowSun = new DirectionalLightData(
            new Vector3(-MathF.Cos(lowElevation), -MathF.Sin(lowElevation), 0.0f),
            Vector3.One,
            DaylightModel.DirectNormalIlluminance(lowElevation));

        var low = Build(lowSun);

        var ratio = (noon.Lighting.Sun?.IlluminanceLux ?? 0.0f) / (low.Lighting.Sun?.IlluminanceLux ?? 1.0f);
        ratio.Should().BeInRange(0.2f, 5.0f);
    }

    [Fact]
    public void Build_WhenGivenAnAdaptedExposure_ShouldUseItAsThePreExposure()
    {
        var adaptedExposure = new Faker().Random.Float(1e-6f, 10.0f);

        var context = Build(NoonSun(), adaptedExposure: adaptedExposure);

        context.Lighting.PreExposure.Should().Be(adaptedExposure);
    }

    [Fact]
    public void Build_WhenGivenAnAdaptedExposure_ShouldPreExposeTheSunPointLightsAndFogByIt()
    {
        var faker = new Faker();
        var adaptedExposure = faker.Random.Float(1e-6f, 10.0f);
        var flux = faker.Random.Float(50.0f, 1600.0f);
        var fogRed = faker.Random.Float(100.0f, 10000.0f);
        var lights = new[] { new PointLightData(Vector3.Zero, Vector3.One, flux, faker.Random.Float(1.0f, 20.0f)) };

        var context = Build(NoonSun(), lights, new Vector3(fogRed, 1.0f, 1.0f), adaptedExposure);

        (context.Lighting.Sun?.IlluminanceLux ?? 0.0f).Should()
            .BeApproximately(NoonIlluminanceLux * adaptedExposure, NoonIlluminanceLux * adaptedExposure * 1e-6f);
        (context.Lighting.PointLights?[0].LuminousFlux ?? 0.0f).Should()
            .BeApproximately(flux * adaptedExposure, flux * adaptedExposure * 1e-6f);
        context.Fog.FogColor.X.Should().BeApproximately(fogRed * adaptedExposure, fogRed * adaptedExposure * 1e-6f);
    }

    [Fact]
    public void Build_WhenGivenTheDefaultSettings_ShouldBoundAutoExposureByThePhysicalCameraLimits()
    {
        var context = Build(NoonSun());

        context.Exposure.MinEv100.Should().Be(PhysicalCamera.MinEv100);
        context.Exposure.MaxEv100.Should().Be(PhysicalCamera.MaxEv100);
    }

    private static DirectionalLightData NoonSun() =>
        new(_noonSunDirection, Vector3.One, NoonIlluminanceLux);

    private static DirectionalLightData SunAtElevation(float elevationDegrees)
    {
        var elevation = float.DegreesToRadians(elevationDegrees);
        var direction = new Vector3(-MathF.Cos(elevation), -MathF.Sin(elevation), 0.0f);

        return new DirectionalLightData(direction, Vector3.One, DaylightModel.DirectNormalIlluminance(elevation));
    }

    private static RenderContext Build(
        DirectionalLightData sun,
        PointLightData[]? pointLights = null,
        Vector3? fogColor = null,
        float? adaptedExposure = null) =>
        RenderContextBuilder.Build(
            view: Matrix4x4.Identity,
            projection: Matrix4x4.Identity,
            cameraPosition: Vector3.Zero,
            fogColor: fogColor ?? Vector3.One,
            viewDistance: 128.0f,
            screenWidth: 1920,
            screenHeight: 1080,
            sun: sun,
            pointLights: pointLights ?? [],
            isUnderwater: false,
            time: 0.0f,
            settings: new GraphicsSettings(),
            atmosphereRayleigh: 1.0f,
            atmosphereMie: 1.0f,
            atmosphereOzone: 1.0f,
            atmosphereMieG: 0.8f,
            adaptedExposure: adaptedExposure);
}
