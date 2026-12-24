using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Exposure;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class ScenePostProcessingTests(GpuDeviceFixture fixture)
{
    private static readonly string[] _ambientOcclusionPasses = ["Depth prepass", "GTAO"];
    private static readonly string[] _atmospherePasses = ["Atmosphere transmittance", "Atmosphere multiple scattering", "Atmosphere sky view"];
    private static readonly string[] _aerialPerspectivePasses = ["Aerial perspective LUT", "Aerial perspective"];
    private static readonly string[] _volumetricPasses = ["Volumetric march", "Volumetric composite"];
    private static readonly string[] _temporalPasses = ["TAA resolve"];
    private static readonly string[] _exposurePasses = ["Exposure histogram", "Exposure average"];
    private static readonly string[] _localExposurePasses = CreateLocalExposurePassNames();
    private static readonly string[] _bloomPasses = CreateBloomPassNames();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_ByDefault_ShouldDeclareEveryPostProcessingPassInPipelineOrder(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);

        var frame = scene.CaptureFrame();

        string[] expected =
        [
            "Occupancy upload",
            .. _atmospherePasses,
            "IBL bake",
            .. _ambientOcclusionPasses,
            "Contact shadows",
            "Sky",
            "Terrain",
            .. _aerialPerspectivePasses,
            "Sun",
            .. _volumetricPasses,
            .. _temporalPasses,
            .. _exposurePasses,
            .. _localExposurePasses,
            .. _bloomPasses,
            "Output"
        ];
        frame.PassNames.Where(expected.Contains).Should().Equal(expected);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static string[] CreateLocalExposurePassNames()
    {
        var levelCount = LocalExposurePyramid.CalculateLevelSizes(SyntheticScene.Width, SyntheticScene.Height).Count;
        return ["Log luminance", .. Enumerable.Range(1, levelCount - 1).Select(level => $"Log luminance level {level}")];
    }

    private static string[] CreateBloomPassNames()
    {
        var levelCount = BloomPyramid.CalculateLevelSizes(SyntheticScene.Width, SyntheticScene.Height).Count;
        return
        [
            .. Enumerable.Range(0, levelCount).Select(level => $"Bloom down {level}"),
            .. Enumerable.Range(0, levelCount - 1).Reverse().Select(level => $"Bloom up {level}")
        ];
    }
}
