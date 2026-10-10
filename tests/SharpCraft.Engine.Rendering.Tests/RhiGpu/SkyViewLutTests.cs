using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SkyViewLutTests(GpuDeviceFixture fixture)
{
    private static readonly AtmosphereSettings _earth = new(1.0f, 1.0f, 1.0f, 0.8f);
    private static readonly float[] _sunsetElevationsDegrees = [10.0f, 6.0f, 3.0f, 1.0f, 0.0f, -1.0f, -3.0f, -6.0f, -9.0f, -12.0f];

    public static TheoryData<GpuBackend, float> HalfPrecisionElevations { get; } = BackendTheoryData.CrossWith([0.5f, 5.0f, 20.0f, 45.0f, 90.0f]);

    public static TheoryData<GpuBackend, float> SolarDiskElevations { get; } = BackendTheoryData.CrossWith([5.0f, 20.0f, 45.0f, 90.0f]);

    public static TheoryData<GpuBackend, float> CivilTwilightElevations { get; } = BackendTheoryData.CrossWith([0.0f, -3.0f, -6.0f]);

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SkyViewLut_WhenSunIsAtZenith_ShouldBeOutshoneByTheSunThreeToElevenTimes(GpuBackend backend)
    {
        var ratio = DaylightModel.DirectHorizontalIlluminance(float.DegreesToRadians(90.0f)) / MeasureSkyIlluminance(backend, 90.0f);

        ratio.Should().BeInRange(3.0f, 11.0f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SkyViewLut_WhenSunIsAtZenith_ShouldMatchTheDaylightModelWithinAFactorOfTwo(GpuBackend backend)
    {
        var expected = DaylightModel.DiffuseHorizontalIlluminance(float.DegreesToRadians(90.0f));

        var measured = MeasureSkyIlluminance(backend, 90.0f);

        measured.Should().BeInRange(expected * 0.5f, expected * 2.0f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SkyViewLut_WhenSunSitsOnTheHorizon_ShouldOutshineTheDirectBeam(GpuBackend backend)
    {
        var sky = MeasureSkyIlluminance(backend, 0.0f);

        sky.Should().BeGreaterThan(DaylightModel.DirectHorizontalIlluminance(0.0f));
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SkyViewLut_WhenSunDescends_ShouldFall(GpuBackend backend)
    {
        var high = MeasureSkyIlluminance(backend, 60.0f);

        var low = MeasureSkyIlluminance(backend, 10.0f);

        low.Should().BeLessThan(high);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(HalfPrecisionElevations))]
    public void SkyViewLut_LookingStraightAtTheSun_ShouldStayInsideHalfPrecision(GpuBackend backend, float elevationDegrees)
    {
        var context = AtmosphereLutRig.CreateContext(elevationDegrees, _earth);

        var radiance = Read(backend, context, AtmosphereLutQuery.ReadSkyView(ResolveToSun(context)));

        radiance.X.Should().BeInRange(0.0f, Photometry.HalfPrecisionMaxValue);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(SolarDiskElevations))]
    public void SkyViewLut_LookingStraightAtTheSun_ShouldBeDimmerThanTheSolarDisk(GpuBackend backend, float elevationDegrees)
    {
        var context = AtmosphereLutRig.CreateContext(elevationDegrees, _earth);
        var illuminance = DaylightModel.DirectNormalIlluminance(float.DegreesToRadians(elevationDegrees));

        var radiance = Read(backend, context, AtmosphereLutQuery.ReadSkyView(ResolveToSun(context)));

        radiance.X.Should().BeLessThan(Photometry.SunDiskLuminance(illuminance) * context.Lighting.PreExposure);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(CivilTwilightElevations))]
    public void SkyViewLut_AtTheZenithDuringCivilTwilight_ShouldStayBlueDominant(GpuBackend backend, float sunElevationDegrees)
    {
        var zenith = MeasureZenith(backend, sunElevationDegrees);

        zenith.Z.Should().BeGreaterThan(zenith.X);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SkyViewLut_AtTheZenithAsTheSunSets_ShouldNeverBrighten(GpuBackend backend)
    {
        var luminances = _sunsetElevationsDegrees.Select(degrees => CalculateLuminance(MeasureZenith(backend, degrees))).ToList();

        luminances.Should().BeInDescendingOrder();
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static Vector3 ResolveToSun(RenderContext context) => AtmosphereLutGraphPass.CreateConstants(context).ToSun;

    private static float CalculateLuminance(Vector4 radiance) =>
        0.2126f * radiance.X + 0.7152f * radiance.Y + 0.0722f * radiance.Z;

    private float MeasureSkyIlluminance(GpuBackend backend, float sunElevationDegrees)
    {
        var context = AtmosphereLutRig.CreateContext(sunElevationDegrees, _earth);

        var illuminance = Read(backend, context, AtmosphereLutQuery.IntegrateIlluminance()) / context.Lighting.PreExposure;

        return (illuminance.X + illuminance.Y + illuminance.Z) / 3.0f;
    }

    private Vector4 MeasureZenith(GpuBackend backend, float sunElevationDegrees)
    {
        var context = AtmosphereLutRig.CreateContext(sunElevationDegrees, _earth);

        return Read(backend, context, AtmosphereLutQuery.ReadSkyView(Vector3.UnitY)) / context.Lighting.PreExposure;
    }

    private Vector4 Read(GpuBackend backend, RenderContext context, AtmosphereLutQuery query)
    {
        using var rig = new AtmosphereLutRig(fixture.GetDevice(backend));
        return rig.Read(context, [query])[0];
    }
}
