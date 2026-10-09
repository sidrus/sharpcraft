using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

[Collection("gpu")]
[Trait("Category", "Gpu")]
public class SunDiskTests(GlContextFixture context)
{
    [Fact]
    public void SunFragment_WhenSunIsAtZenith_ShouldRenderTheDiskAtItsPhysicalLuminance()
    {
        var elevation = float.DegreesToRadians(90.0f);
        var illuminance = DaylightModel.DirectNormalIlluminance(elevation);
        var preExposure = DaylightModel.PreExposure(elevation);

        var absolute = RenderDiskCenter(illuminance, preExposure) / preExposure;

        absolute.Should().BeApproximately(1.469467e9f, 1.469467e9f * 0.05f);
    }

    [Fact]
    public void SunFragment_WhenSunIsAtZenith_ShouldKeepTheDiskInsideHalfPrecision()
    {
        var elevation = float.DegreesToRadians(90.0f);

        var preExposed = RenderDiskCenter(
            DaylightModel.DirectNormalIlluminance(elevation),
            DaylightModel.PreExposure(elevation));

        preExposed.Should().BeInRange(1.0f, Photometry.HalfPrecisionMaxValue);
    }

    [Fact]
    public void SunFragment_WhenSunIsLowInTheSky_ShouldDimWithTheDirectBeam()
    {
        var high = float.DegreesToRadians(60.0f);
        var low = float.DegreesToRadians(5.0f);

        var highLuminance = RenderDiskCenter(DaylightModel.DirectNormalIlluminance(high), DaylightModel.PreExposure(high))
            / DaylightModel.PreExposure(high);
        var lowLuminance = RenderDiskCenter(DaylightModel.DirectNormalIlluminance(low), DaylightModel.PreExposure(low))
            / DaylightModel.PreExposure(low);

        lowLuminance.Should().BeLessThan(highLuminance);
    }

    private float RenderDiskCenter(float illuminanceLux, float preExposure)
    {
        using var probe = new ShaderProbe(context.Gl, Path.Combine("Passes", "sun.frag"));

        var result = probe.Render(program =>
        {
            program.SetUniform("sunColor", Vector3.One);
            program.SetUniform("sunLuminance", Photometry.SunDiskLuminance(illuminanceLux) * preExposure);
            program.SetUniform("sunElevation", 1.0f);
            program.SetUniform("elevationFade", 1.0f);
        });

        return result.X;
    }
}
