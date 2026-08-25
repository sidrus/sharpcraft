using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Lighting;

public class DaylightModelTests
{
    private static readonly float[] _descendingElevationsDegrees =
        [90.0f, 60.0f, 30.0f, 15.0f, 5.0f, 2.0f, 1.0f, 0.5f, 0.0f, -3.0f, -6.0f, -12.0f, -18.0f];

    [Fact]
    public void DirectNormalIlluminance_WhenSunIsAtZenith_ShouldMatchMeasuredClearSkyDaylight()
    {
        var illuminance = DaylightModel.DirectNormalIlluminance(float.DegreesToRadians(90.0f));

        illuminance.Should().BeInRange(81000.0f, 105000.0f);
    }

    [Fact]
    public void DirectNormalIlluminance_WhenSunReachesTheHorizon_ShouldCollapseByThreeOrdersOfMagnitude()
    {
        var illuminance = DaylightModel.DirectNormalIlluminance(0.0f);

        illuminance.Should().BeInRange(10.0f, 1000.0f);
    }

    [Fact]
    public void DirectNormalIlluminance_WhenSunIsBelowTheHorizon_ShouldBeZero()
    {
        var illuminance = DaylightModel.DirectNormalIlluminance(float.DegreesToRadians(-2.0f));

        illuminance.Should().Be(0.0f);
    }

    [Fact]
    public void HorizontalIlluminance_WhenSunIsBelowTheHorizon_ShouldBeSkylightAlone()
    {
        var elevation = float.DegreesToRadians(-8.0f);

        var total = DaylightModel.HorizontalIlluminance(elevation);

        total.Should().BeApproximately(DaylightModel.DiffuseHorizontalIlluminance(elevation), 1e-4f);
    }

    [Fact]
    public void HorizontalIlluminance_WhenSunIsAtZenith_ShouldMatchMeasuredClearSkyDaylight()
    {
        var total = DaylightModel.HorizontalIlluminance(float.DegreesToRadians(90.0f));

        total.Should().BeInRange(100000.0f, 130000.0f);
    }

    [Fact]
    public void DirectHorizontalIlluminance_WhenSunIsThirtyDegreesUp_ShouldBeHalfOfDirectNormal()
    {
        var elevation = float.DegreesToRadians(30.0f);

        var horizontal = DaylightModel.DirectHorizontalIlluminance(elevation);

        horizontal.Should().BeApproximately(DaylightModel.DirectNormalIlluminance(elevation) * 0.5f, 1.0f);
    }

    [Fact]
    public void DiffuseHorizontalIlluminance_WhenSunIsAtZenith_ShouldMatchMeasuredClearSkyRange()
    {
        var illuminance = DaylightModel.DiffuseHorizontalIlluminance(float.DegreesToRadians(90.0f));

        illuminance.Should().BeInRange(9000.0f, 25000.0f);
    }

    [Fact]
    public void DiffuseHorizontalIlluminance_WhenSunIsAtZenith_ShouldBeOutshoneByTheSunThreeToElevenTimes()
    {
        var elevation = float.DegreesToRadians(90.0f);

        var ratio = DaylightModel.DirectHorizontalIlluminance(elevation) / DaylightModel.DiffuseHorizontalIlluminance(elevation);

        ratio.Should().BeInRange(3.0f, 11.0f);
    }

    [Fact]
    public void DiffuseHorizontalIlluminance_WhenSunIsLowInTheSky_ShouldExceedTheDirectBeam()
    {
        var elevation = float.DegreesToRadians(5.0f);

        var diffuse = DaylightModel.DiffuseHorizontalIlluminance(elevation);

        diffuse.Should().BeGreaterThan(DaylightModel.DirectHorizontalIlluminance(elevation));
    }

    [Fact]
    public void DiffuseHorizontalIlluminance_WhenSunSitsOnTheHorizon_ShouldBeAboutFourHundredLux()
    {
        var illuminance = DaylightModel.DiffuseHorizontalIlluminance(0.0f);

        illuminance.Should().BeApproximately(400.0f, 1.0f);
    }

    [Fact]
    public void DiffuseHorizontalIlluminance_WhenSunIsSixDegreesBelowHorizon_ShouldMatchCivilTwilight()
    {
        var illuminance = DaylightModel.DiffuseHorizontalIlluminance(float.DegreesToRadians(-6.0f));

        illuminance.Should().BeInRange(1.0f, 10.0f);
    }

    [Fact]
    public void DiffuseHorizontalIlluminance_WhenSunIsWellBelowTheHorizon_ShouldFloorBetweenStarlightAndFullMoon()
    {
        var illuminance = DaylightModel.DiffuseHorizontalIlluminance(float.DegreesToRadians(-30.0f));

        illuminance.Should().BeInRange(0.001f, 1.0f);
    }

    [Fact]
    public void DiffuseHorizontalIlluminance_WhenSunDescends_ShouldNeverBrighten()
    {
        var readings = _descendingElevationsDegrees
            .Select(degrees => DaylightModel.DiffuseHorizontalIlluminance(float.DegreesToRadians(degrees)))
            .ToArray();

        readings.Should().BeInDescendingOrder();
    }

    [Fact]
    public void DirectNormalIlluminance_WhenSunDescends_ShouldNeverBrighten()
    {
        var readings = _descendingElevationsDegrees
            .Select(degrees => DaylightModel.DirectNormalIlluminance(float.DegreesToRadians(degrees)))
            .ToArray();

        readings.Should().BeInDescendingOrder();
    }
}
