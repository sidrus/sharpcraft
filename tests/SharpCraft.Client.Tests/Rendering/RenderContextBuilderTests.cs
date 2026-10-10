using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Sdk.UI;
using System.Numerics;

namespace SharpCraft.Client.Tests.Rendering;

public class RenderContextBuilderTests
{
    private readonly Faker _faker = new();

    private PointLightData CreateLight() => new(
        new Vector3(_faker.Random.Float(-50f, 50f), _faker.Random.Float(0f, 100f), _faker.Random.Float(-50f, 50f)),
        Vector3.One,
        _faker.Random.Float(50f, 1600f),
        _faker.Random.Float(1f, 20f));

    private static RenderContext Build(IGraphicsSettings settings, bool isUnderwater, float viewDistance)
    {
        return RenderContextBuilder.Build(
            Matrix4x4.Identity, Matrix4x4.Identity, Vector3.Zero,
            fogColor: Vector3.One, viewDistance: viewDistance,
            screenWidth: 800, screenHeight: 600,
            sun: new DirectionalLightData(Vector3.UnitY, Vector3.One),
            pointLights: [],
            isUnderwater: isUnderwater, time: 0f,
            settings: settings,
            atmosphereRayleigh: 1f, atmosphereMie: 1f, atmosphereOzone: 1f, atmosphereMieG: 0.8f);
    }

    [Fact]
    public void Build_WhenUnderwater_ShouldClampFogNearAndFar()
    {
        var context = Build(new GraphicsSettings(), isUnderwater: true, viewDistance: 128f);

        context.Fog.FogNear.Should().Be(0f);
        context.Fog.FogFar.Should().Be(20f);
    }

    [Fact]
    public void Build_WhenNotUnderwater_ShouldScaleFogByViewDistanceAndSettings()
    {
        var settings = new GraphicsSettings { FogNearFactor = 0.25f, FogFarFactor = 0.9f };

        var context = Build(settings, isUnderwater: false, viewDistance: 200f);

        context.Fog.FogNear.Should().Be(200f * 0.25f);
        context.Fog.FogFar.Should().Be(200f * 0.9f);
    }

    [Fact]
    public void Build_WithMorePointLightsThanCap_ShouldTruncateToMaxPointLights()
    {
        var settings = new GraphicsSettings { MaxPointLights = 2 };
        var lights = new[] { CreateLight(), CreateLight(), CreateLight() };

        var context = RenderContextBuilder.Build(
            Matrix4x4.Identity, Matrix4x4.Identity, Vector3.Zero,
            fogColor: Vector3.One, viewDistance: 100f,
            screenWidth: 800, screenHeight: 600,
            sun: new DirectionalLightData(Vector3.UnitY, Vector3.One),
            pointLights: lights,
            isUnderwater: false, time: 0f,
            settings: settings,
            atmosphereRayleigh: 1f, atmosphereMie: 1f, atmosphereOzone: 1f, atmosphereMieG: 0.8f);

        context.Lighting.PointLights.Should().HaveCount(2);
    }

    [Fact]
    public void Build_WithFewerPointLightsThanCap_ShouldKeepAll()
    {
        var settings = new GraphicsSettings { MaxPointLights = 8 };
        var lights = new[] { CreateLight() };

        var context = RenderContextBuilder.Build(
            Matrix4x4.Identity, Matrix4x4.Identity, Vector3.Zero,
            fogColor: Vector3.One, viewDistance: 100f,
            screenWidth: 800, screenHeight: 600,
            sun: new DirectionalLightData(Vector3.UnitY, Vector3.One),
            pointLights: lights,
            isUnderwater: false, time: 0f,
            settings: settings,
            atmosphereRayleigh: 1f, atmosphereMie: 1f, atmosphereOzone: 1f, atmosphereMieG: 0.8f);

        context.Lighting.PointLights.Should().HaveCount(1);
    }

    [Fact]
    public void Build_WithConfiguredSettings_ShouldMapThemToContext()
    {
        var settings = new GraphicsSettings
        {
            UseIbl = false,
            SsaoRadius = 3.3f,
            Gamma = 1.9f,
            NormalStrength = 4.2f,
            UseContactShadows = false,
        };

        var context = Build(settings, isUnderwater: false, viewDistance: 100f);

        context.Effects.UseIbl.Should().BeFalse();
        context.Effects.SsaoRadius.Should().Be(3.3f);
        context.Exposure.Gamma.Should().Be(1.9f);
        context.Pbr.NormalStrength.Should().Be(4.2f);
        context.Effects.UseContactShadows.Should().BeFalse();
    }
}