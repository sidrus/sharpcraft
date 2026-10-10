using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SkyIlluminanceTests(GpuDeviceFixture fixture)
{
    public static TheoryData<GpuBackend, float> HalfPrecisionElevations { get; } = BackendTheoryData.CrossWith([0.5f, 5.0f, 20.0f, 45.0f, 90.0f]);

    public static TheoryData<GpuBackend, float> SolarDiskElevations { get; } = BackendTheoryData.CrossWith([5.0f, 20.0f, 45.0f, 90.0f]);

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SkyRadiance_WhenSunIsAtZenith_ShouldBeOutshoneByTheSunThreeToElevenTimes(GpuBackend backend)
    {
        var elevation = float.DegreesToRadians(90.0f);

        var ratio = DaylightModel.DirectHorizontalIlluminance(elevation) / IntegrateSkyIlluminance(backend, elevation);

        ratio.Should().BeInRange(3.0f, 11.0f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SkyRadiance_WhenSunIsAtZenith_ShouldMatchTheDaylightModelWithinAFactorOfTwo(GpuBackend backend)
    {
        var elevation = float.DegreesToRadians(90.0f);
        var expected = DaylightModel.DiffuseHorizontalIlluminance(elevation);

        var measured = IntegrateSkyIlluminance(backend, elevation);

        measured.Should().BeInRange(expected * 0.5f, expected * 2.0f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SkyRadiance_WhenSunSitsOnTheHorizon_ShouldOutshineTheDirectBeam(GpuBackend backend)
    {
        var elevation = 0.0f;

        var sky = IntegrateSkyIlluminance(backend, elevation);

        sky.Should().BeGreaterThan(DaylightModel.DirectHorizontalIlluminance(elevation));
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SkyRadiance_WhenSunDescends_ShouldFall(GpuBackend backend)
    {
        var high = IntegrateSkyIlluminance(backend, float.DegreesToRadians(60.0f));

        var low = IntegrateSkyIlluminance(backend, float.DegreesToRadians(10.0f));

        low.Should().BeLessThan(high);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(HalfPrecisionElevations))]
    public void SkyRadiance_LookingStraightAtTheSun_ShouldStayInsideHalfPrecision(GpuBackend backend, float elevationDegrees)
    {
        var elevation = float.DegreesToRadians(elevationDegrees);
        var sun = SkySun.AtElevation(elevation, DaylightModel.ExtraterrestrialIlluminanceLux * DaylightModel.PreExposure(elevation));

        var radiance = new SkyProbe(fixture.GetDevice(backend)).MeasureRadiance(sun, sun.ToSun);

        radiance.X.Should().BeInRange(0.0f, Photometry.HalfPrecisionMaxValue);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(SolarDiskElevations))]
    public void SkyRadiance_LookingStraightAtTheSun_ShouldBeDimmerThanTheSolarDisk(GpuBackend backend, float elevationDegrees)
    {
        var elevation = float.DegreesToRadians(elevationDegrees);
        var preExposure = DaylightModel.PreExposure(elevation);
        var illuminance = DaylightModel.DirectNormalIlluminance(elevation);
        var sun = SkySun.AtElevation(elevation, DaylightModel.ExtraterrestrialIlluminanceLux * preExposure);

        var radiance = new SkyProbe(fixture.GetDevice(backend)).MeasureRadiance(sun, sun.ToSun);

        radiance.X.Should().BeLessThan(Photometry.SunDiskLuminance(illuminance) * preExposure);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private float IntegrateSkyIlluminance(GpuBackend backend, float elevationRadians)
    {
        var result = new SkyProbe(fixture.GetDevice(backend)).MeasureIlluminance(SkySun.AtElevation(elevationRadians, DaylightModel.ExtraterrestrialIlluminanceLux));

        return (result.X + result.Y + result.Z) / 3.0f;
    }
}
