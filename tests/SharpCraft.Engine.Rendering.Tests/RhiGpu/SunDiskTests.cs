using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SunDiskTests(GpuDeviceFixture fixture)
{
    private static readonly ShaderManifestEntry _diskCenter = new("sun_disk_center_vs", "SunDisk.hlsl", "VSDiskCenter", ShaderStage.Vertex, []);

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SunFragment_WhenSunIsAtZenith_ShouldRenderTheDiskAtItsPhysicalLuminance(GpuBackend backend)
    {
        var elevation = float.DegreesToRadians(90.0f);
        var illuminance = DaylightModel.DirectNormalIlluminance(elevation);
        var preExposure = DaylightModel.PreExposure(elevation);

        var absolute = RenderDiskCenter(backend, illuminance, preExposure) / preExposure;

        absolute.Should().BeApproximately(1.469467e9f, 1.469467e9f * 0.05f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SunFragment_WhenSunIsAtZenith_ShouldKeepTheDiskInsideHalfPrecision(GpuBackend backend)
    {
        var elevation = float.DegreesToRadians(90.0f);

        var preExposed = RenderDiskCenter(backend, DaylightModel.DirectNormalIlluminance(elevation), DaylightModel.PreExposure(elevation));

        preExposed.Should().BeInRange(1.0f, Photometry.HalfPrecisionMaxValue);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SunFragment_WhenSunIsLowInTheSky_ShouldDimWithTheDirectBeam(GpuBackend backend)
    {
        var high = float.DegreesToRadians(60.0f);
        var low = float.DegreesToRadians(5.0f);

        var highLuminance = RenderDiskCenter(backend, DaylightModel.DirectNormalIlluminance(high), DaylightModel.PreExposure(high))
            / DaylightModel.PreExposure(high);
        var lowLuminance = RenderDiskCenter(backend, DaylightModel.DirectNormalIlluminance(low), DaylightModel.PreExposure(low))
            / DaylightModel.PreExposure(low);

        lowLuminance.Should().BeLessThan(highLuminance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private float RenderDiskCenter(GpuBackend backend, float illuminanceLux, float preExposure)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var shaders = new ShaderLibrary(Path.Combine(AppContext.BaseDirectory, "Shaders"), backend);
        var target = new ProbeRenderTarget(probe, new ProbeTargetSize(1, 1, Format.Rgba32Float));
        var pipeline = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(probe.CompileShader(_diskCenter), shaders.Load("sun_ps"), [Format.Rgba32Float], CullMode.None, BlendMode.Opaque),
            "Sun disk center");
        var constants = new SunConstants
        {
            Luminance = Photometry.SunDiskLuminance(illuminanceLux) * preExposure,
            Color = Vector3.One,
            Elevation = 1.0f,
            ElevationFade = 1.0f
        };

        var center = target.Draw(pipeline, constants).Single();
        device.Release(pipeline);
        target.Release();
        return center.X;
    }
}
