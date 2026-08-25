using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

[Collection("gpu")]
public class SkyIlluminanceTests(GlContextFixture context)
{
    [Fact]
    public void SkyRadiance_WhenSunIsAtZenith_ShouldBeOutshoneByTheSunThreeToElevenTimes()
    {
        var elevation = float.DegreesToRadians(90.0f);

        var ratio = DaylightModel.DirectHorizontalIlluminance(elevation) / IntegrateSkyIlluminance(elevation);

        ratio.Should().BeInRange(3.0f, 11.0f);
    }

    [Fact]
    public void SkyRadiance_WhenSunIsAtZenith_ShouldMatchTheDaylightModelWithinAFactorOfTwo()
    {
        var elevation = float.DegreesToRadians(90.0f);
        var expected = DaylightModel.DiffuseHorizontalIlluminance(elevation);

        var measured = IntegrateSkyIlluminance(elevation);

        measured.Should().BeInRange(expected * 0.5f, expected * 2.0f);
    }

    [Fact]
    public void SkyRadiance_WhenSunSitsOnTheHorizon_ShouldOutshineTheDirectBeam()
    {
        var elevation = 0.0f;

        var sky = IntegrateSkyIlluminance(elevation);

        sky.Should().BeGreaterThan(DaylightModel.DirectHorizontalIlluminance(elevation));
    }

    [Fact]
    public void SkyRadiance_WhenSunDescends_ShouldFall()
    {
        var high = IntegrateSkyIlluminance(float.DegreesToRadians(60.0f));

        var low = IntegrateSkyIlluminance(float.DegreesToRadians(10.0f));

        low.Should().BeLessThan(high);
    }

    private float IntegrateSkyIlluminance(float elevationRadians)
    {
        using var probe = new ShaderProbe(context.Gl, Path.Combine("Tests", "sky_illuminance.frag"));

        var toSun = new Vector3(MathF.Cos(elevationRadians), MathF.Sin(elevationRadians), 0.0f);
        var illuminance = DaylightModel.DirectNormalIlluminance(elevationRadians);

        var result = probe.Render(program =>
        {
            program.SetUniform("sunDirection", Vector3.Normalize(toSun));
            program.SetUniform("sunIlluminance", new Vector3(illuminance));
            program.SetUniform("mieG", 0.8f);
        });

        return (result.X + result.Y + result.Z) / 3.0f;
    }
}
