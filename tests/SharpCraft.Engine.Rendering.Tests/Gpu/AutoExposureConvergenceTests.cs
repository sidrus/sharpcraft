using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.PostProcessing;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

[Collection("gpu")]
[Trait("Category", "Gpu")]
public class AutoExposureConvergenceTests(GlContextFixture context)
{
    private const float MiddleGray = 0.1041667f;
    private const float BinTolerance = 0.06f;

    [Theory]
    [InlineData(100.0f)]
    [InlineData(1000.0f)]
    [InlineData(10000.0f)]
    [InlineData(100000.0f)]
    public void ReadDisplayGain_WhenSceneIsUniformlyLit_ShouldRenderMiddleGrayAtEveryLightLevel(float illuminanceLux)
    {
        var luminance = Photometry.LambertianLuminance(illuminanceLux, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);
        var preExposure = PhysicalCamera.ExposureFromAverageLuminance(luminance);
        var frame = luminance * preExposure;

        var displayed = frame * Converge(frame, preExposure);

        displayed.Should().BeApproximately(MiddleGray, MiddleGray * BinTolerance);
    }

    [Theory]
    [InlineData(8.0f)]
    [InlineData(0.125f)]
    public void ReadDisplayGain_WhenPreExposureDoesNotMatchTheScene_ShouldStillRenderMiddleGray(float preExposureError)
    {
        var luminance = Photometry.LambertianLuminance(50000.0f, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);
        var preExposure = PhysicalCamera.ExposureFromAverageLuminance(luminance) * preExposureError;
        var frame = luminance * preExposure;

        var displayed = frame * Converge(frame, preExposure);

        displayed.Should().BeApproximately(MiddleGray, MiddleGray * BinTolerance);
    }

    [Fact]
    public void ReadDisplayGain_WhenTheFrameMixesBrightAndDarkRegions_ShouldExposeForTheSceneAverage()
    {
        var luminance = Photometry.LambertianLuminance(50000.0f, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);
        var preExposure = PhysicalCamera.ExposureFromAverageLuminance(luminance);
        var frame = luminance * preExposure;

        var displayed = frame * Converge(frame / 8.0f, frame * 8.0f, preExposure);

        displayed.Should().BeApproximately(MiddleGray, MiddleGray * BinTolerance);
    }

    [Fact]
    public void ReadDisplayGain_WhenSceneIsBrighterThanTheExposureCeiling_ShouldClampAtMaximumEv100()
    {
        var preExposure = 1e-5f;

        var gain = Converge(frameLuminance: 1e4f, preExposure);

        gain.Should().BeApproximately(PhysicalCamera.ExposureFromEv100(PhysicalCamera.MaxEv100) / preExposure, 1e-6f);
    }

    [Fact]
    public void ReadDisplayGain_WhenSceneIsDarkerThanTheExposureFloor_ShouldClampAtMinimumEv100()
    {
        var preExposure = 100.0f;

        var gain = Converge(frameLuminance: 0.1f, preExposure);

        gain.Should().BeApproximately(PhysicalCamera.ExposureFromEv100(PhysicalCamera.MinEv100) / preExposure, 1e-3f);
    }

    private float Converge(float frameLuminance, float preExposure) =>
        Converge(frameLuminance, frameLuminance, preExposure);

    private float Converge(float lowerFrameLuminance, float upperFrameLuminance, float preExposure)
    {
        var gl = context.Gl;
        const int size = 64;

        var hdr = UniformEnvironment.CreateSplitTexture2D(gl, lowerFrameLuminance, upperFrameLuminance, size);
        using var autoExposure = new AutoExposure(gl);

        autoExposure.Update(
            hdr,
            size,
            size,
            minEv100: PhysicalCamera.MinEv100,
            maxEv100: PhysicalCamera.MaxEv100,
            inversePreExposure: 1.0f / preExposure,
            adaptationRate: 1.0f,
            deltaSeconds: 100.0f);

        var gain = autoExposure.ReadDisplayGain();
        gl.DeleteTexture(hdr);

        return gain;
    }
}
