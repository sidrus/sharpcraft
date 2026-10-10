using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.IBL;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;

namespace SharpCraft.Engine.Rendering.Tests.IBL;

public class IblBakeInputsTests
{
    private const float Precision = 1e-5f;

    private readonly Faker _faker = new();

    [Fact]
    public void FromContext_WhenThereIsNoSun_ShouldBakeTheFallbackSunWithoutIlluminance()
    {
        var context = CreateContext(null);

        var inputs = IblBakeInputs.FromContext(context);

        inputs.ToSun.X.Should().BeApproximately(-0.8f / MathF.Sqrt(0.9f), Precision);
        inputs.ToSun.Y.Should().BeApproximately(0.5f / MathF.Sqrt(0.9f), Precision);
        inputs.ToSun.Z.Should().BeApproximately(-0.1f / MathF.Sqrt(0.9f), Precision);
        inputs.SunColor.Should().Be(new Vector3(1.0f, 0.95f, 0.8f));
        inputs.SunIlluminance.Should().Be(0.0f);
    }

    [Fact]
    public void FromContext_WhenThereIsASun_ShouldBakeTowardItWithThePreExposedExtraterrestrialIlluminance()
    {
        var direction = new Vector3(_faker.Random.Float(-1.0f, 1.0f), _faker.Random.Float(-1.0f, -0.1f), _faker.Random.Float(-1.0f, 1.0f));
        var context = CreateContext(new DirectionalLightData(direction, Vector3.One, _faker.Random.Float(1.0f, 1000.0f)));

        var inputs = IblBakeInputs.FromContext(context);

        var expected = Vector3.Normalize(-direction);
        inputs.ToSun.X.Should().BeApproximately(expected.X, Precision);
        inputs.ToSun.Y.Should().BeApproximately(expected.Y, Precision);
        inputs.ToSun.Z.Should().BeApproximately(expected.Z, Precision);
        inputs.SunIlluminance.Should().BeApproximately(DaylightModel.ExtraterrestrialIlluminanceLux * context.Lighting.PreExposure, 1.0f);
    }

    private RenderContext CreateContext(DirectionalLightData? sun) =>
        new(
            default,
            default,
            new SceneLighting(sun, [], _faker.Random.Float(1e-4f, 1.0f)),
            default,
            default,
            new AtmosphereSettings(1.0f, 1.0f, 1.0f, _faker.Random.Float(0.5f, 0.9f)),
            default,
            false,
            0.0f);
}
