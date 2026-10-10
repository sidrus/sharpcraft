using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class IblSkyCaptureTests(GpuDeviceFixture fixture)
{
    private const float MieG = 0.8f;

    private static readonly Vector3 _nightZenithTint = new(0.45f, 0.70f, 1.40f);
    private static readonly ShaderManifestEntry _capture = new("ibl_sky_capture_probe_cs", "IblSkyCaptureProbe.hlsl", "CSMain", ShaderStage.Compute, []);

    private static readonly GpuBackend[] _backends = [GpuBackend.D3D12, GpuBackend.Vulkan];

    private static readonly (float Elevation, float ViewX, float ViewY, float ViewZ)[] _cases =
    [
        (90.0f, 0.0f, 1.0f, 0.0f),
        (90.0f, 0.7071f, 0.7071f, 0.0f),
        (45.0f, 0.0f, 1.0f, 0.0f),
        (45.0f, 0.0f, 0.2f, 0.98f),
        (10.0f, 0.0f, 1.0f, 0.0f),
        (10.0f, 0.7071f, 0.1f, 0.7f)
    ];

    public static TheoryData<GpuBackend, float, float, float, float> ViewCases { get; } = CreateViewCases();

    [Theory]
    [MemberData(nameof(ViewCases))]
    public void Capture_ForAnyViewDirection_ShouldMatchTheRadianceTheSkyboxDraws(
        GpuBackend backend, float sunElevationDegrees, float viewX, float viewY, float viewZ)
    {
        var device = fixture.GetDevice(backend);
        var elevation = float.DegreesToRadians(sunElevationDegrees);
        var illuminance = DaylightModel.ExtraterrestrialIlluminanceLux * DaylightModel.PreExposure(elevation);
        var sun = SkySun.AtElevation(elevation, illuminance);
        var viewDirection = Vector3.Normalize(new Vector3(viewX, viewY, viewZ));

        var captured = Capture(device, viewDirection, sun, 0.0f);
        var drawn = new SkyProbe(device).MeasureRadiance(sun, viewDirection);

        ShouldMatch(captured, new Vector3(drawn.X, drawn.Y, drawn.Z));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Capture_WhenTheSunIsFarBelowTheHorizon_ShouldStillReflectTheNightSky(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var elevation = float.DegreesToRadians(-30.0f);
        var preExposure = DaylightModel.PreExposure(elevation);
        var sun = SkySun.AtElevation(elevation, DaylightModel.ExtraterrestrialIlluminanceLux * preExposure);
        var nightSkyLuminance = Photometry.NightSkyLuminance * preExposure;

        var captured = Capture(device, Vector3.UnitY, sun, nightSkyLuminance);
        var drawn = new SkyProbe(device).MeasureRadiance(sun, Vector3.UnitY);

        ShouldMatch(captured, new Vector3(drawn.X, drawn.Y, drawn.Z) + (nightSkyLuminance * _nightZenithTint));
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

    private static Vector4 Capture(IGpuDevice device, Vector3 viewDirection, SkySun sun, float nightSkyLuminance)
    {
        var probe = new GpuProbe(device);
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_capture)), _capture.Name);

        var captured = new StorageReadback(device).Read((commands, output) =>
        {
            commands.SetPipeline(pipeline);
            commands.PushConstants(new IblSkyCaptureProbeConstants(viewDirection, output, sun.ToSun, MieG, Vector3.One, sun.Illuminance, nightSkyLuminance));
            commands.Dispatch(1, 1, 1);
        });
        device.Release(pipeline);
        return captured;
    }

    private static void ShouldMatch(Vector4 captured, Vector3 expected)
    {
        captured.X.Should().BeApproximately(expected.X, MathF.Max(expected.X * 0.01f, 1e-6f));
        captured.Y.Should().BeApproximately(expected.Y, MathF.Max(expected.Y * 0.01f, 1e-6f));
        captured.Z.Should().BeApproximately(expected.Z, MathF.Max(expected.Z * 0.01f, 1e-6f));
    }
}
