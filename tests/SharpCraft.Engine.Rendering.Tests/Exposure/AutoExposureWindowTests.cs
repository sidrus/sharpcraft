using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Exposure;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Exposure;

public class AutoExposureWindowTests
{
    private static readonly float[] _elevationsDegrees = [90.0f, 60.0f, 30.0f, 15.0f, 5.0f, 0.0f, -6.0f, -12.0f, -30.0f];

    private const float CoalAlbedo = 0.04f;
    private const float FreshSnowAlbedo = 0.81f;

    [Theory]
    [InlineData(90.0f)]
    [InlineData(30.0f)]
    [InlineData(5.0f)]
    [InlineData(0.0f)]
    [InlineData(-6.0f)]
    [InlineData(-30.0f)]
    public void MinLogLuminance_WhenSceneIsTheDarkestNaturalSurface_ShouldStillFallInsideTheHistogramWindow(float elevationDegrees)
    {
        var exposed = PreExposedLuminance(elevationDegrees, CoalAlbedo);

        MathF.Log2(exposed).Should().BeGreaterThan(HistogramExposure.MinLogLuminance);
    }

    [Theory]
    [InlineData(90.0f)]
    [InlineData(30.0f)]
    [InlineData(5.0f)]
    [InlineData(0.0f)]
    [InlineData(-6.0f)]
    [InlineData(-30.0f)]
    public void MaxLogLuminance_WhenSceneIsTheBrightestNaturalSurface_ShouldStillFallInsideTheHistogramWindow(float elevationDegrees)
    {
        var exposed = PreExposedLuminance(elevationDegrees, FreshSnowAlbedo);

        MathF.Log2(exposed).Should().BeLessThan(HistogramExposure.MaxLogLuminance);
    }

    [Fact]
    public void MinLogLuminance_WhenComparedToTheMiddleGrayTarget_ShouldLeaveAtLeastFourStopsOfShadowHeadroom()
    {
        var middleGray = MathF.Log2(0.1041667f);

        (middleGray - HistogramExposure.MinLogLuminance).Should().BeGreaterThan(4.0f);
    }

    [Fact]
    public void MaxLogLuminance_WhenComparedToTheMiddleGrayTarget_ShouldLeaveAtLeastFourStopsOfHighlightHeadroom()
    {
        var middleGray = MathF.Log2(0.1041667f);

        (HistogramExposure.MaxLogLuminance - middleGray).Should().BeGreaterThan(4.0f);
    }

    [Fact]
    public void PreExposure_WhenSunSweepsTheWholeDay_ShouldKeepEveryNaturalSurfaceInsideTheHistogramWindow()
    {
        var readings = _elevationsDegrees
            .SelectMany(degrees => new[]
            {
                MathF.Log2(PreExposedLuminance(degrees, CoalAlbedo)),
                MathF.Log2(PreExposedLuminance(degrees, FreshSnowAlbedo)),
            })
            .ToArray();

        readings.Should().AllSatisfy(reading =>
            reading.Should().BeInRange(HistogramExposure.MinLogLuminance, HistogramExposure.MaxLogLuminance));
    }

    private static float PreExposedLuminance(float elevationDegrees, float albedo)
    {
        var elevation = float.DegreesToRadians(elevationDegrees);
        var luminance = Photometry.LambertianLuminance(
            DaylightModel.HorizontalIlluminance(elevation),
            cosIncidence: 1.0f,
            albedo);

        return luminance * DaylightModel.PreExposure(elevation);
    }
}
