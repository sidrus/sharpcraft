using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

[Collection("gpu")]
[Trait("Category", "Gpu")]
public class TwilightSkyTests(GlContextFixture context)
{
    private static readonly float[] _sunsetElevationsDegrees = [10.0f, 6.0f, 3.0f, 1.0f, 0.0f, -1.0f, -3.0f, -6.0f, -9.0f, -12.0f];

    [Theory]
    [InlineData(0.0f)]
    [InlineData(-3.0f)]
    [InlineData(-6.0f)]
    public void SkyRadiance_AtTheZenithDuringCivilTwilight_ShouldStayBlueDominant(float sunElevationDegrees)
    {
        var zenith = RenderZenith(sunElevationDegrees);

        zenith.Z.Should().BeGreaterThan(zenith.X);
    }

    [Fact]
    public void SkyRadiance_AtTheZenithAsTheSunSets_ShouldNeverBrighten()
    {
        var luminances = _sunsetElevationsDegrees.Select(degrees => CalculateLuminance(RenderZenith(degrees))).ToList();

        luminances.Should().BeInDescendingOrder();
    }

    private static float CalculateLuminance(Vector4 radiance) =>
        0.2126f * radiance.X + 0.7152f * radiance.Y + 0.0722f * radiance.Z;

    private Vector4 RenderZenith(float sunElevationDegrees)
    {
        var elevation = float.DegreesToRadians(sunElevationDegrees);
        var toSun = new Vector3(MathF.Cos(elevation), MathF.Sin(elevation), 0.0f);

        using var probe = new ShaderProbe(context.Gl, Path.Combine("Tests", "sky_radiance.frag"));

        return probe.Render(program =>
        {
            program.SetUniform("probeDirection", Vector3.UnitY);
            program.SetUniform("sunDirection", toSun);
            program.SetUniform("sunIlluminance", new Vector3(DaylightModel.ExtraterrestrialIlluminanceLux));
            program.SetUniform("mieG", 0.8f);
        });
    }
}
