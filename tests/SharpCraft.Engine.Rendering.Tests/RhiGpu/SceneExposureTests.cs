using System.Globalization;
using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SceneExposureTests(GpuDeviceFixture fixture, ITestOutputHelper output)
{
    private const float GroundRadiusPixels = 4.0f;
    private const float ToleranceStops = 1.0f;

    private static readonly Vector3 _openGround = new(8.0f, 1.0f, -9.0f);

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_OnceTheExposureHasConverged_ShouldDisplayTheMiddleGrayGroundWithinAStopOfMiddleGray(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.UseTaa = false;
        scene.PostProcessing.VolumetricEnabled = false;

        var display = scene.RenderUntilConverged();

        var center = SyntheticScene.ProjectToPixel(_openGround);
        var ground = Enumerable.Range(0, SyntheticScene.Width * SyntheticScene.Height)
            .Where(index => Vector2.Distance(new Vector2((index % SyntheticScene.Width) + 0.5f, (index / SyntheticScene.Width) + 0.5f), center) <= GroundRadiusPixels)
            .Average(index => (display[index].X + display[index].Y + display[index].Z) / 3.0f);
        var middleGray = PhysicalCamera.ExposureFromAverageLuminance(1.0f);
        var probe = new OutputTransformProbe(device);
        var darkest = probe.Resolve(new OutputTransformCase(middleGray * MathF.Pow(2.0f, -ToleranceStops), 1.0f)).Average();
        var brightest = probe.Resolve(new OutputTransformCase(middleGray * MathF.Pow(2.0f, ToleranceStops), 1.0f)).Average();
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Ground displays at {ground:F4}, within [{darkest:F4}, {brightest:F4}]."));
        ground.Should().BeInRange(darkest, brightest);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }
}
