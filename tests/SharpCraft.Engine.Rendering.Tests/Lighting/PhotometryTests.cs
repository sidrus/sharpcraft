using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Lighting;

public class PhotometryTests
{
    [Fact]
    public void LambertianLuminance_WhenLitAtNormalIncidence_ShouldBeIlluminanceTimesAlbedoOverPi()
    {
        var luminance = Photometry.LambertianLuminance(illuminanceLux: 100000.0f, cosIncidence: 1.0f, albedo: 0.18f);

        luminance.Should().BeApproximately(5729.578f, 0.01f);
    }

    [Fact]
    public void LambertianLuminance_WhenLitAtSixtyDegrees_ShouldFallToHalfOfNormalIncidence()
    {
        var luminance = Photometry.LambertianLuminance(illuminanceLux: 100000.0f, cosIncidence: 0.5f, albedo: 0.18f);

        luminance.Should().BeApproximately(2864.789f, 0.01f);
    }

    [Fact]
    public void LambertianLuminance_WhenSurfaceFacesAwayFromTheLight_ShouldBeZero()
    {
        var luminance = Photometry.LambertianLuminance(illuminanceLux: 100000.0f, cosIncidence: -0.4f, albedo: 0.18f);

        luminance.Should().Be(0.0f);
    }

    [Fact]
    public void SunDiskLuminance_WhenIlluminanceIsMiddaySunlight_ShouldBeAboutOnePointFiveBillionNits()
    {
        var luminance = Photometry.SunDiskLuminance(illuminanceLux: 100000.0f);

        luminance.Should().BeApproximately(1.469467e9f, 2e6f);
    }

    [Fact]
    public void SunSolidAngleSteradians_WhenMeasuredFromEarth_ShouldBeAboutSixtyEightMicrosteradians()
    {
        Photometry.SunSolidAngleSteradians.Should().BeApproximately(6.805e-5f, 1e-8f);
    }

    [Fact]
    public void SunAngularRadiusRadians_WhenExpressedInDegrees_ShouldBeHalfOfTheSolarAngularDiameter()
    {
        var diameterDegrees = float.RadiansToDegrees(Photometry.SunAngularRadiusRadians) * 2.0f;

        diameterDegrees.Should().BeApproximately(0.5334f, 1e-4f);
    }

    [Fact]
    public void SunDiskLuminance_WhenScaledBackByItsSolidAngle_ShouldReturnTheOriginalIlluminance()
    {
        var recovered = Photometry.SunDiskLuminance(illuminanceLux: 100000.0f) * Photometry.SunSolidAngleSteradians;

        recovered.Should().BeApproximately(100000.0f, 1.0f);
    }

    [Fact]
    public void SunPenumbraWidth_WhenOccluderIsOneMeterAway_ShouldBeAboutNineMillimeters()
    {
        var width = Photometry.SunPenumbraWidth(occluderDistance: 1.0f);

        width.Should().BeApproximately(0.0093085f, 1e-6f);
    }

    [Fact]
    public void SunPenumbraWidth_WhenOccluderDistanceDoubles_ShouldDoubleTheWidth()
    {
        var near = Photometry.SunPenumbraWidth(occluderDistance: 4.0f);

        var far = Photometry.SunPenumbraWidth(occluderDistance: 8.0f);

        far.Should().BeApproximately(near * 2.0f, 1e-6f);
    }

    [Fact]
    public void PointLightIntensity_WhenSourceIsIsotropic_ShouldBeLuminousFluxOverFourPi()
    {
        var intensity = Photometry.PointLightIntensity(luminousFluxLumens: 1600.0f);

        intensity.Should().BeApproximately(127.32395f, 0.001f);
    }

    [Fact]
    public void SpotLightIntensity_WhenConeHalfAngleIsSixtyDegrees_ShouldConcentrateFluxIntoTheCone()
    {
        var intensity = Photometry.SpotLightIntensity(luminousFluxLumens: 1600.0f, halfAngleRadians: MathF.PI / 3.0f);

        intensity.Should().BeApproximately(509.29581f, 0.001f);
    }

    [Fact]
    public void SpotLightIntensity_WhenConeNarrows_ShouldExceedTheIsotropicIntensity()
    {
        var isotropic = Photometry.PointLightIntensity(luminousFluxLumens: 1600.0f);

        var narrow = Photometry.SpotLightIntensity(luminousFluxLumens: 1600.0f, halfAngleRadians: MathF.PI / 12.0f);

        narrow.Should().BeGreaterThan(isotropic * 20.0f);
    }

    [Fact]
    public void SpotLightIntensity_WhenConeOpensToTheWholeSphere_ShouldEqualThePointLightIntensity()
    {
        var isotropic = Photometry.PointLightIntensity(luminousFluxLumens: 1600.0f);

        var openCone = Photometry.SpotLightIntensity(luminousFluxLumens: 1600.0f, halfAngleRadians: MathF.PI);

        openCone.Should().BeApproximately(isotropic, 0.001f);
    }
}
