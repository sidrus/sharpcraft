using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Lighting;

public class PhysicalCameraTests
{
    [Fact]
    public void Ev100FromCameraSettings_WhenSetToSunnySixteen_ShouldBeAboutFifteen()
    {
        var ev100 = PhysicalCamera.Ev100FromCameraSettings(aperture: 16.0f, shutterSeconds: 1.0f / 125.0f, sensitivity: 100.0f);

        ev100.Should().BeApproximately(14.9658f, 0.001f);
    }

    [Fact]
    public void Ev100FromCameraSettings_WhenSensitivityDoubles_ShouldDropOneStop()
    {
        var baseline = PhysicalCamera.Ev100FromCameraSettings(aperture: 16.0f, shutterSeconds: 1.0f / 125.0f, sensitivity: 100.0f);

        var doubled = PhysicalCamera.Ev100FromCameraSettings(aperture: 16.0f, shutterSeconds: 1.0f / 125.0f, sensitivity: 200.0f);

        doubled.Should().BeApproximately(baseline - 1.0f, 0.001f);
    }

    [Theory]
    [InlineData(0.001f)]
    [InlineData(0.01f)]
    [InlineData(1.0f)]
    [InlineData(100.0f)]
    [InlineData(5729.578f)]
    [InlineData(1000000.0f)]
    [InlineData(1e9f)]
    public void ExposureFromEv100_WhenRoundTrippedFromAverageLuminance_ShouldMatchPhotometricExposure(float averageLuminance)
    {
        var expected = 1.0f / (9.6f * averageLuminance);

        var exposure = PhysicalCamera.ExposureFromEv100(PhysicalCamera.Ev100FromAverageLuminance(averageLuminance));

        exposure.Should().BeApproximately(expected, expected * 1e-4f);
    }

    [Theory]
    [InlineData(-6.0f)]
    [InlineData(0.0f)]
    [InlineData(15.0f)]
    [InlineData(19.0f)]
    public void MaxLuminanceFromEv100_WhenScaledByItsOwnExposure_ShouldSaturateAtUnity(float ev100)
    {
        var saturating = PhysicalCamera.MaxLuminanceFromEv100(ev100) * PhysicalCamera.ExposureFromEv100(ev100);

        saturating.Should().BeApproximately(1.0f, 1e-5f);
    }

    [Fact]
    public void Ev100FromAverageLuminance_WhenSceneIsFullMoonlit_ShouldBeSlightlyBelowZero()
    {
        var luminance = Photometry.LambertianLuminance(illuminanceLux: 1.0f, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);

        var ev100 = PhysicalCamera.Ev100FromAverageLuminance(luminance);

        ev100.Should().BeApproximately(-1.1255f, 0.001f);
    }

    [Fact]
    public void Ev100FromAverageLuminance_WhenSceneIsMiddayDaylight_ShouldMatchPhotographicDaylightRange()
    {
        var luminance = Photometry.LambertianLuminance(illuminanceLux: 100000.0f, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);

        var ev100 = PhysicalCamera.Ev100FromAverageLuminance(luminance);

        ev100.Should().BeInRange(15.0f, 16.0f);
    }

    [Theory]
    [InlineData(100.0f)]
    [InlineData(1000.0f)]
    [InlineData(10000.0f)]
    [InlineData(100000.0f)]
    public void ExposureFromAverageLuminance_WhenSceneIlluminanceVaries_ShouldRenderMiddleGrayAtOneLevel(float illuminanceLux)
    {
        var luminance = Photometry.LambertianLuminance(illuminanceLux, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);

        var exposed = luminance * PhysicalCamera.ExposureFromAverageLuminance(luminance);

        exposed.Should().BeApproximately(0.1041667f, 1e-5f);
    }

    [Fact]
    public void ExposureFromEv100_WhenCameraIsSetToSunnySixteen_ShouldRenderMiddleGrayUnderSeventyThousandLux()
    {
        var ev100 = PhysicalCamera.Ev100FromCameraSettings(aperture: 16.0f, shutterSeconds: 1.0f / 125.0f, sensitivity: 100.0f);
        var luminance = Photometry.LambertianLuminance(illuminanceLux: 69813.2f, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);

        var exposed = luminance * PhysicalCamera.ExposureFromEv100(ev100);

        exposed.Should().BeApproximately(0.1041667f, 1e-4f);
    }

    [Fact]
    public void ExposureFromEv100_WhenCameraIsSetToSunnySixteenUnderFullDaylight_ShouldSitHalfAStopHot()
    {
        var ev100 = PhysicalCamera.Ev100FromCameraSettings(aperture: 16.0f, shutterSeconds: 1.0f / 125.0f, sensitivity: 100.0f);
        var luminance = Photometry.LambertianLuminance(illuminanceLux: 100000.0f, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);

        var exposed = luminance * PhysicalCamera.ExposureFromEv100(ev100);

        exposed.Should().BeApproximately(0.14921f, 1e-4f);
    }

    [Fact]
    public void Ev100FromAverageLuminance_WhenSceneIsFullMoonlit_ShouldStayInsideTheExposureLimits()
    {
        var luminance = Photometry.LambertianLuminance(illuminanceLux: 1.0f, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);

        var ev100 = PhysicalCamera.Ev100FromAverageLuminance(luminance);

        ev100.Should().BeInRange(PhysicalCamera.MinEv100, PhysicalCamera.MaxEv100);
    }

    [Fact]
    public void ExposureFromAverageLuminance_WhenSceneIsFullMoonlit_ShouldRenderDarkButNotBlack()
    {
        var luminance = Photometry.LambertianLuminance(illuminanceLux: 1.0f, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);

        var exposed = luminance * PhysicalCamera.ExposureFromAverageLuminance(luminance);

        exposed.Should().BeInRange(0.01f, 0.5f);
    }

    [Theory]
    [InlineData(-6.0f)]
    [InlineData(0.0f)]
    [InlineData(10.0f)]
    [InlineData(19.0f)]
    public void ExposureFromEv100_WhenEv100RisesByOneStop_ShouldHalveTheExposure(float ev100)
    {
        var brighter = PhysicalCamera.ExposureFromEv100(ev100);

        var darker = PhysicalCamera.ExposureFromEv100(ev100 + 1.0f);

        darker.Should().BeApproximately(brighter * 0.5f, brighter * 1e-4f);
    }

    [Fact]
    public void MaxLuminanceFromEv100_WhenEv100IsZero_ShouldBeTheSaturationLuminanceOfTheReferenceCamera()
    {
        var saturating = PhysicalCamera.MaxLuminanceFromEv100(0.0f);

        saturating.Should().BeApproximately(1.2f, 1e-4f);
    }

    [Fact]
    public void ExposureFromAverageLuminance_WhenSceneIsDarkerThanTheFloor_ShouldClampAtMinimumEv100()
    {
        var starlit = Photometry.LambertianLuminance(illuminanceLux: 0.002f, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);

        var exposure = PhysicalCamera.ExposureFromAverageLuminance(starlit);

        exposure.Should().BeApproximately(PhysicalCamera.ExposureFromEv100(PhysicalCamera.MinEv100), 1e-4f);
    }

    [Fact]
    public void ExposureFromAverageLuminance_WhenSceneIsBrighterThanTheCeiling_ShouldClampAtMaximumEv100()
    {
        var exposure = PhysicalCamera.ExposureFromAverageLuminance(1e9f);

        exposure.Should().BeApproximately(PhysicalCamera.ExposureFromEv100(PhysicalCamera.MaxEv100), 1e-11f);
    }
}
