using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class TwilightSkyTests(GpuDeviceFixture fixture)
{
    private static readonly float[] _sunsetElevationsDegrees = [10.0f, 6.0f, 3.0f, 1.0f, 0.0f, -1.0f, -3.0f, -6.0f, -9.0f, -12.0f];

    public static TheoryData<GpuBackend, float> CivilTwilightElevations { get; } = BackendTheoryData.CrossWith([0.0f, -3.0f, -6.0f]);

    [Theory]
    [MemberData(nameof(CivilTwilightElevations))]
    public void SkyRadiance_AtTheZenithDuringCivilTwilight_ShouldStayBlueDominant(GpuBackend backend, float sunElevationDegrees)
    {
        var zenith = RenderZenith(backend, sunElevationDegrees);

        zenith.Z.Should().BeGreaterThan(zenith.X);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SkyRadiance_AtTheZenithAsTheSunSets_ShouldNeverBrighten(GpuBackend backend)
    {
        var luminances = _sunsetElevationsDegrees.Select(degrees => CalculateLuminance(RenderZenith(backend, degrees))).ToList();

        luminances.Should().BeInDescendingOrder();
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static float CalculateLuminance(Vector4 radiance) =>
        0.2126f * radiance.X + 0.7152f * radiance.Y + 0.0722f * radiance.Z;

    private Vector4 RenderZenith(GpuBackend backend, float sunElevationDegrees)
    {
        var sun = SkySun.AtElevation(float.DegreesToRadians(sunElevationDegrees), DaylightModel.ExtraterrestrialIlluminanceLux);

        return new SkyProbe(fixture.GetDevice(backend)).MeasureRadiance(sun, Vector3.UnitY);
    }
}
