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
    private static readonly string[] _volumetricPasses = ["Volumetric march", "Volumetric composite"];
    private static readonly string[] _temporalPasses = ["TAA resolve"];
    private static readonly string[] _exposurePasses = ["Exposure histogram", "Exposure average"];
    private static readonly string[] _localExposurePasses = CreateLocalExposurePassNames();
    private static readonly string[] _bloomPasses = CreateBloomPassNames();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_ByDefault_ShouldDeclareEveryPostProcessingPassInTheLegacyOrder(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);

        var frame = scene.CaptureFrame();

        string[] expected =
        [
            .. _ambientOcclusionPasses,
            "Sky",
            "Terrain",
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

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenSsaoIsOff_ShouldDropTheDepthPrepassAndGtao(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.Settings.UseSsao = false;

        var frame = scene.CaptureFrame();

        frame.PassNames.Should().NotContain(_ambientOcclusionPasses).And.Contain(_temporalPasses);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenVolumetricsAreDisabled_ShouldDropTheVolumetricPasses(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.PostProcessing.VolumetricEnabled = false;

        var frame = scene.CaptureFrame();

        frame.PassNames.Should().NotContain(_volumetricPasses).And.Contain(_ambientOcclusionPasses);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenTheVolumetricIntensityIsZero_ShouldDropTheVolumetricPasses(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.PostProcessing.VolumetricIntensity = 0.0f;

        var frame = scene.CaptureFrame();

        frame.PassNames.Should().NotContain(_volumetricPasses).And.Contain(_ambientOcclusionPasses);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenTaaIsOff_ShouldDropTheResolve(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.UseTaa = false;

        var frame = scene.CaptureFrame();

        frame.PassNames.Should().NotContain(_temporalPasses).And.Contain(_exposurePasses);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenTheLocalExposureStrengthIsZero_ShouldDropTheLogLuminancePasses(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.Settings.LocalExposureStrength = 0.0f;

        var frame = scene.CaptureFrame();

        frame.PassNames.Should().NotContain(_localExposurePasses).And.Contain(_bloomPasses);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenBloomIsOff_ShouldDropTheBloomPasses(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.UseBloom = false;

        var frame = scene.CaptureFrame();

        frame.PassNames.Should().NotContain(_bloomPasses).And.Contain(_localExposurePasses);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenTheBloomIntensityIsZero_ShouldDropTheBloomPasses(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.PostProcessing.BloomIntensity = 0.0f;

        var frame = scene.CaptureFrame();

        frame.PassNames.Should().NotContain(_bloomPasses).And.Contain(_localExposurePasses);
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
