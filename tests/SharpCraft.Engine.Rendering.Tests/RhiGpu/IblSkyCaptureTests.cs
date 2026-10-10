using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class IblSkyCaptureTests(GpuDeviceFixture fixture)
{
    private static readonly AtmosphereSettings _earth = new(1.0f, 1.0f, 1.0f, 0.8f);
    private static readonly Vector3 _nightZenithTint = new(0.45f, 0.70f, 1.40f);

    private static readonly GpuBackend[] _backends = [GpuBackend.D3D12, GpuBackend.Vulkan];

    private static readonly (float Elevation, float ViewX, float ViewY, float ViewZ)[] _cases =
    [
        (90.0f, 0.0f, 1.0f, 0.0f),
        (60.0f, 0.7071f, 0.7071f, 0.0f),
        (45.0f, 0.0f, 1.0f, 0.0f),
        (20.0f, 0.0f, 0.2f, 0.98f),
        (10.0f, 0.0f, 1.0f, 0.0f),
        (3.0f, 0.7071f, 0.1f, 0.7f)
    ];

    public static TheoryData<GpuBackend, float, float, float, float> ViewCases { get; } = CreateViewCases();

    [Theory]
    [MemberData(nameof(ViewCases))]
    public void Capture_ForAnyViewDirection_ShouldMatchTheSkyViewLutTheSkyDraws(
        GpuBackend backend, float sunElevationDegrees, float viewX, float viewY, float viewZ)
    {
        var device = fixture.GetDevice(backend);
        var context = AtmosphereLutRig.CreateContext(sunElevationDegrees, _earth);
        var direction = Vector3.Normalize(new Vector3(viewX, viewY, viewZ));
        using var rig = new AtmosphereLutRig(device);

        var values = rig.Read(context, [AtmosphereLutQuery.ReadSkyView(direction), AtmosphereLutQuery.CaptureSky(direction, 0.0f)]);

        ShouldMatch(values[1], DropAlpha(values[0]));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Capture_WhenTheSunIsFarBelowTheHorizon_ShouldAddTheNightSkyAtTheZenith(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var context = AtmosphereLutRig.CreateContext(-30.0f, _earth);
        var nightSkyLuminance = Photometry.NightSkyLuminance * context.Lighting.PreExposure;
        using var rig = new AtmosphereLutRig(device);

        var values = rig.Read(context, [AtmosphereLutQuery.ReadSkyView(Vector3.UnitY), AtmosphereLutQuery.CaptureSky(Vector3.UnitY, nightSkyLuminance)]);

        ShouldMatch(values[1], DropAlpha(values[0]) + (nightSkyLuminance * _nightZenithTint));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static TheoryData<GpuBackend, float, float, float, float> CreateViewCases()
    {
        var data = new TheoryData<GpuBackend, float, float, float, float>();
        foreach (var backend in _backends)
        {
            foreach (var (elevation, viewX, viewY, viewZ) in _cases)
            {
                data.Add(backend, elevation, viewX, viewY, viewZ);
            }
        }

        return data;
    }

    private static Vector3 DropAlpha(Vector4 value) => new(value.X, value.Y, value.Z);

    private static void ShouldMatch(Vector4 captured, Vector3 expected)
    {
        captured.X.Should().BeApproximately(expected.X, MathF.Max(expected.X * 0.01f, 1e-6f));
        captured.Y.Should().BeApproximately(expected.Y, MathF.Max(expected.Y * 0.01f, 1e-6f));
        captured.Z.Should().BeApproximately(expected.Z, MathF.Max(expected.Z * 0.01f, 1e-6f));
    }
}
