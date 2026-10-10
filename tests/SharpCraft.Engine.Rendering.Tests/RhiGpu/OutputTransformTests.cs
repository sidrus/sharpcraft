using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class OutputTransformTests(GpuDeviceFixture fixture)
{
    private const float DitherBound = 2.0f / 255.0f;
    private const float BrightBloomSource = 4.0f;
    private const float WeakBloomStrength = 0.02f;
    private const float StrongBloomStrength = 0.5f;
    private const float MinBloomResponse = 0.05f;

    [Theory]
    [InlineData(GpuBackend.D3D12, float.PositiveInfinity)]
    [InlineData(GpuBackend.D3D12, float.NaN)]
    [InlineData(GpuBackend.Vulkan, float.PositiveInfinity)]
    [InlineData(GpuBackend.Vulkan, float.NaN)]
    public void OutputTransform_ForANonFiniteSceneValue_ShouldRenderWhite(GpuBackend backend, float sceneLuminance)
    {
        var display = Resolve(backend, new OutputTransformCase(sceneLuminance, 1.0f));

        display.Should().AllSatisfy(channel => channel.Should().BeGreaterThanOrEqualTo(1.0f - DitherBound));
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12, 100.0f)]
    [InlineData(GpuBackend.D3D12, 33000.0f)]
    [InlineData(GpuBackend.D3D12, Photometry.HalfPrecisionMaxValue)]
    [InlineData(GpuBackend.Vulkan, 100.0f)]
    [InlineData(GpuBackend.Vulkan, 33000.0f)]
    [InlineData(GpuBackend.Vulkan, Photometry.HalfPrecisionMaxValue)]
    public void OutputTransform_ForASceneValueFarAboveTheExposureTarget_ShouldRenderWhite(GpuBackend backend, float sceneLuminance)
    {
        var display = Resolve(backend, new OutputTransformCase(sceneLuminance, 1.0f));

        display.Should().AllSatisfy(channel => channel.Should().BeGreaterThanOrEqualTo(1.0f - DitherBound));
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12, float.NegativeInfinity)]
    [InlineData(GpuBackend.D3D12, -1000.0f)]
    [InlineData(GpuBackend.D3D12, -0.5f)]
    [InlineData(GpuBackend.Vulkan, float.NegativeInfinity)]
    [InlineData(GpuBackend.Vulkan, -1000.0f)]
    [InlineData(GpuBackend.Vulkan, -0.5f)]
    public void OutputTransform_ForANegativeSceneValue_ShouldRenderBlack(GpuBackend backend, float sceneLuminance)
    {
        var display = Resolve(backend, new OutputTransformCase(sceneLuminance, 1.0f));

        display.Should().AllSatisfy(channel => channel.Should().BeLessThanOrEqualTo(DitherBound));
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void OutputTransform_ForAMeteredMiddleGray_ShouldRenderMiddleGray(GpuBackend backend)
    {
        var gain = PhysicalCamera.ExposureFromAverageLuminance(Photometry.LambertianLuminance(1.0f, 1.0f, Photometry.MiddleGrayReflectance));

        var display = Resolve(backend, new OutputTransformCase(Photometry.MiddleGrayReflectance, gain));

        display.Should().AllSatisfy(channel => channel.Should().BeInRange(DitherBound, 1.0f - DitherBound));
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void OutputTransform_ForABrightBloomSource_ShouldRespondToBloomStrength(GpuBackend backend)
    {
        var gray = Photometry.MiddleGrayReflectance;

        var weak = Resolve(backend, new OutputTransformCase(gray, 1.0f, BrightBloomSource, WeakBloomStrength));
        var strong = Resolve(backend, new OutputTransformCase(gray, 1.0f, BrightBloomSource, StrongBloomStrength));

        strong.Average().Should().BeGreaterThan(weak.Average() + MinBloomResponse);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private IReadOnlyList<float> Resolve(GpuBackend backend, OutputTransformCase outputCase) =>
        new OutputTransformProbe(fixture.GetDevice(backend)).Resolve(outputCase);
}
