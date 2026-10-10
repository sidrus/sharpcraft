using System.Globalization;
using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Exposure;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class ScenePreExposureTests(GpuDeviceFixture fixture, ITestOutputHelper output)
{
    private const float ToleranceStops = 2.0f;
    private const float SunElevationDegrees = 45.0f;
    private const int AdaptationFrames = 60;
    private const int ObservedFrames = 8;
    private const float HistogramBinStops = (HistogramExposure.MaxLogLuminance - HistogramExposure.MinLogLuminance) / 254.0f;

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenEveryFrameIsPreExposedByTheRawReadBackExposure_ShouldHoldThePreExposureWithinOneHistogramBin(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.SunElevationDegrees = SunElevationDegrees;
        scene.RenderUntilMeshed();
        for (var frame = 0; frame < AdaptationFrames; frame++)
        {
            scene.RenderFrame();
        }

        var preExposures = Enumerable.Range(0, ObservedFrames).Select(_ => MathF.Log2(scene.CaptureFrame().PreExposure)).ToList();

        var spread = preExposures.Max() - preExposures.Min();
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Pre-exposure spread {spread:G5} stops over {ObservedFrames} frames, one bin {HistogramBinStops:G5} stops."));
        spread.Should().BeLessThanOrEqualTo(HistogramBinStops);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_OnceTheCaveExposureHasConverged_ShouldShadeTheTorchLitChamberWithinTwoStopsOfMiddleGray(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device, SyntheticPreset.Cave);
        scene.MakeFramesRepeatable();
        scene.RenderUntilConverged();

        var frame = scene.CaptureFrame();

        var mean = frame.SceneColor.Average(texel => (texel.X + texel.Y + texel.Z) / 3.0f);
        var middleGray = PhysicalCamera.ExposureFromAverageLuminance(1.0f);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Mean channel {mean:G5} at pre-exposure {frame.PreExposure:G5}, middle gray {middleGray:G5}."));
        mean.Should().BeInRange(middleGray * MathF.Pow(2.0f, -ToleranceStops), middleGray * MathF.Pow(2.0f, ToleranceStops));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenThePreExposureIsDarkAdaptedInDaylight_ShouldKeepEverySceneColorChannelFiniteAndAtMostTheHalfPrecisionCeiling(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.MakeFramesRepeatable();
        scene.SunElevationDegrees = SunElevationDegrees;
        scene.AdaptedExposureOverride = PhysicalCamera.ExposureFromEv100(PhysicalCamera.MinEv100);
        scene.RenderUntilMeshed();

        var frame = scene.CaptureFrame();

        var channels = frame.SceneColor
            .SelectMany(texel => new[] { texel.X, texel.Y, texel.Z })
            .ToList();
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Brightest channel {channels.Max():G5} at pre-exposure {frame.PreExposure:G5}."));
        channels.Should().AllSatisfy(channel => channel.Should().BeInRange(float.MinValue, Photometry.HalfPrecisionSceneCeiling));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }
}
