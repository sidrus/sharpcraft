using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Engine.Rendering.Tests.Frame;

public class SunShadowCascadesTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Compute_WhenTheFrameHasNoSun_ShouldReturnNoCascades()
    {
        var context = CreateContext(new DirectionalLightData(CreateSunDirection(), Vector3.One, _faker.Random.Float(1.0f, 100000.0f)));

        var cascades = SunShadowCascades.Compute(context with { Lighting = context.Lighting with { Sun = null } });

        cascades.Should().BeNull();
    }

    [Fact]
    public void Compute_WhenTheSunGivesNoLight_ShouldReturnNoCascades()
    {
        var sun = new DirectionalLightData(CreateSunDirection(), Vector3.One, -_faker.Random.Float(0.0f, 100.0f));

        var cascades = SunShadowCascades.Compute(CreateContext(sun));

        cascades.Should().BeNull();
    }

    [Fact]
    public void Compute_WhenTheSunShines_ShouldCastTheReversedDepthCascadesAlongTheSunDirection()
    {
        var sun = new DirectionalLightData(CreateSunDirection(), Vector3.One, _faker.Random.Float(1.0f, 100000.0f));
        var context = CreateContext(sun);
        var expected = ShadowCascades.ComputeReversedDepth(
            context.Camera.View,
            context.Camera.Projection,
            sun.Direction,
            ShadowMapSettings.ShadowDistance,
            ShadowMapSettings.MapSize,
            ShadowMapSettings.CascadeCount);

        var cascades = SunShadowCascades.Compute(context);

        var matrices = cascades?.LightSpaceMatrices;
        var splits = cascades?.SplitDepths;
        matrices.Should().Equal(expected.LightSpaceMatrices);
        splits.Should().Equal(expected.SplitDepths);
    }

    private Vector3 CreateSunDirection()
    {
        var elevation = float.DegreesToRadians(_faker.Random.Float(5.0f, 85.0f));
        var azimuth = float.DegreesToRadians(_faker.Random.Float(0.0f, 360.0f));
        return -new Vector3(MathF.Cos(elevation) * MathF.Cos(azimuth), MathF.Sin(elevation), MathF.Cos(elevation) * MathF.Sin(azimuth));
    }

    private RenderContext CreateContext(DirectionalLightData sun)
    {
        var position = new Vector3(_faker.Random.Float(-100.0f, 100.0f), _faker.Random.Float(0.0f, 100.0f), _faker.Random.Float(-100.0f, 100.0f));
        var width = _faker.Random.Int(64, 1920);
        var height = _faker.Random.Int(64, 1080);
        return RenderContextBuilder.Build(
            view: Matrix4x4.CreateLookAt(position, position + Vector3.UnitZ, Vector3.UnitY),
            projection: ReversedZ.InfinitePerspective(float.DegreesToRadians(_faker.Random.Float(40.0f, 100.0f)), (float)width / height, 0.1f),
            cameraPosition: position,
            fogColor: Vector3.One,
            viewDistance: _faker.Random.Float(16.0f, 512.0f),
            screenWidth: width,
            screenHeight: height,
            sun: sun,
            pointLights: [],
            isUnderwater: false,
            time: _faker.Random.Float(0.0f, 1000.0f),
            settings: new GraphicsSettings(),
            atmosphereRayleigh: 1.0f,
            atmosphereMie: 1.0f,
            atmosphereOzone: 1.0f,
            atmosphereMieG: 0.8f);
    }
}
