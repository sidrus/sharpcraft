using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

[Collection("gpu")]
[Trait("Category", "Gpu")]
public class IblSkyCaptureTests(GlContextFixture context)
{
    private const float MieG = 0.8f;

    private static readonly Vector3 _nightZenithTint = new(0.45f, 0.70f, 1.40f);

    [Theory]
    [InlineData(90.0f, 0.0f, 1.0f, 0.0f)]
    [InlineData(90.0f, 0.7071f, 0.7071f, 0.0f)]
    [InlineData(45.0f, 0.0f, 1.0f, 0.0f)]
    [InlineData(45.0f, 0.0f, 0.2f, 0.98f)]
    [InlineData(10.0f, 0.0f, 1.0f, 0.0f)]
    [InlineData(10.0f, 0.7071f, 0.1f, 0.7f)]
    public void Capture_ForAnyViewDirection_ShouldMatchTheRadianceTheSkyboxDraws(
        float sunElevationDegrees, float viewX, float viewY, float viewZ)
    {
        var elevation = float.DegreesToRadians(sunElevationDegrees);
        var toSun = new Vector3(MathF.Cos(elevation), MathF.Sin(elevation), 0.0f);
        var illuminance = DaylightModel.ExtraterrestrialIlluminanceLux * DaylightModel.PreExposure(elevation);
        var viewDirection = Vector3.Normalize(new Vector3(viewX, viewY, viewZ));

        var captured = Capture(viewDirection, toSun, illuminance);
        var drawn = Drawn(viewDirection, toSun, illuminance);

        captured.X.Should().BeApproximately(drawn.X, MathF.Max(drawn.X * 0.01f, 1e-6f));
        captured.Y.Should().BeApproximately(drawn.Y, MathF.Max(drawn.Y * 0.01f, 1e-6f));
        captured.Z.Should().BeApproximately(drawn.Z, MathF.Max(drawn.Z * 0.01f, 1e-6f));
    }

    [Fact]
    public void Capture_WhenTheSunIsFarBelowTheHorizon_ShouldStillReflectTheNightSky()
    {
        var elevation = float.DegreesToRadians(-30.0f);
        var toSun = new Vector3(MathF.Cos(elevation), MathF.Sin(elevation), 0.0f);
        var preExposure = DaylightModel.PreExposure(elevation);
        var illuminance = DaylightModel.ExtraterrestrialIlluminanceLux * preExposure;
        var nightSkyLuminance = Photometry.NightSkyLuminance * preExposure;

        var captured = Capture(Vector3.UnitY, toSun, illuminance, nightSkyLuminance);
        var drawn = Drawn(Vector3.UnitY, toSun, illuminance);
        var expected = new Vector3(drawn.X, drawn.Y, drawn.Z) + nightSkyLuminance * _nightZenithTint;

        captured.X.Should().BeApproximately(expected.X, MathF.Max(expected.X * 0.01f, 1e-6f));
        captured.Y.Should().BeApproximately(expected.Y, MathF.Max(expected.Y * 0.01f, 1e-6f));
        captured.Z.Should().BeApproximately(expected.Z, MathF.Max(expected.Z * 0.01f, 1e-6f));
    }

    private Vector4 Capture(Vector3 viewDirection, Vector3 toSun, float illuminance, float nightSkyLuminance = 0.0f)
    {
        using var probe = new ShaderProbe(context.Gl, "Passes/ibl_sky_capture.frag");

        return probe.Render(program =>
        {
            program.SetUniform("probeDirection", viewDirection);
            program.SetUniform("sunDir", toSun);
            program.SetUniform("sunColor", Vector3.One);
            program.SetUniform("sunIlluminance", illuminance);
            program.SetUniform("nightSkyLuminance", nightSkyLuminance);
            program.SetUniform("mieG", MieG);
        });
    }

    private Vector4 Drawn(Vector3 viewDirection, Vector3 toSun, float illuminance)
    {
        using var probe = new ShaderProbe(context.Gl, "Tests/sky_radiance.frag");

        return probe.Render(program =>
        {
            program.SetUniform("probeDirection", viewDirection);
            program.SetUniform("sunDirection", toSun);
            program.SetUniform("sunIlluminance", new Vector3(illuminance));
            program.SetUniform("mieG", MieG);
        });
    }
}
