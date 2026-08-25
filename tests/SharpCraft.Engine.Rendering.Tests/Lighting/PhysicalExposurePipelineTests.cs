using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Lighting;

public class PhysicalExposurePipelineTests
{
    private static readonly float[] _descendingElevationsDegrees =
        [90.0f, 60.0f, 30.0f, 15.0f, 5.0f, 0.0f, -6.0f, -30.0f];

    [Fact]
    public void HorizontalIlluminance_WhenSunIsUp_ShouldBeTheSumOfTheDirectAndDiffuseComponents()
    {
        var elevation = float.DegreesToRadians(40.0f);

        var total = DaylightModel.HorizontalIlluminance(elevation);

        total.Should().BeApproximately(
            DaylightModel.DirectHorizontalIlluminance(elevation) + DaylightModel.DiffuseHorizontalIlluminance(elevation),
            1.0f);
    }

    [Theory]
    [InlineData(90.0f)]
    [InlineData(30.0f)]
    [InlineData(5.0f)]
    [InlineData(0.0f)]
    [InlineData(-6.0f)]
    [InlineData(-30.0f)]
    public void PreExposure_WhenAppliedToMiddleGrayGround_ShouldRenderTheSameLevelAtEveryTimeOfDay(float elevationDegrees)
    {
        var elevation = float.DegreesToRadians(elevationDegrees);
        var groundLuminance = Photometry.LambertianLuminance(
            DaylightModel.HorizontalIlluminance(elevation),
            cosIncidence: 1.0f,
            albedo: Photometry.MiddleGrayReflectance);

        var exposed = groundLuminance * DaylightModel.PreExposure(elevation);

        exposed.Should().BeApproximately(0.1041667f, 1e-4f);
    }

    [Fact]
    public void PreExposure_WhenSceneIsMiddayDaylight_ShouldKeepTheSunDiskInsideHalfPrecision()
    {
        var elevation = float.DegreesToRadians(90.0f);

        var exposedSunDisk = Photometry.SunDiskLuminance(DaylightModel.DirectNormalIlluminance(elevation))
            * DaylightModel.PreExposure(elevation);

        exposedSunDisk.Should().BeInRange(1.0f, Photometry.HalfPrecisionMaxValue);
    }

    [Fact]
    public void PreExposure_WhenSceneIsMiddayDaylight_ShouldKeepFreshSnowInsideHalfPrecision()
    {
        var elevation = float.DegreesToRadians(90.0f);
        var snowLuminance = Photometry.LambertianLuminance(
            DaylightModel.HorizontalIlluminance(elevation),
            cosIncidence: 1.0f,
            albedo: 0.81f);

        var exposedSnow = snowLuminance * DaylightModel.PreExposure(elevation);

        exposedSnow.Should().BeInRange(0.1f, Photometry.HalfPrecisionMaxValue);
    }

    [Fact]
    public void PreExposure_WhenSunDescends_ShouldNeverFall()
    {
        var readings = _descendingElevationsDegrees
            .Select(degrees => DaylightModel.PreExposure(float.DegreesToRadians(degrees)))
            .ToArray();

        readings.Should().BeInAscendingOrder();
    }

    [Fact]
    public void PreExposure_WhenMiddayIsComparedToNight_ShouldSpanManyOrdersOfMagnitude()
    {
        var midday = DaylightModel.PreExposure(float.DegreesToRadians(90.0f));

        var night = DaylightModel.PreExposure(float.DegreesToRadians(-30.0f));

        (night / midday).Should().BeGreaterThan(1e6f);
    }
}
