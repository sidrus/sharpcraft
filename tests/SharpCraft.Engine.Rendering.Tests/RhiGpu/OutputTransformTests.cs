using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class OutputTransformTests(GpuDeviceFixture fixture)
{
    private const int Size = 4;
    private const float DitherBound = 2.0f / 255.0f;

    private static readonly TextureState _pixelRead = new(BarrierSync.PixelShading, BarrierAccess.ShaderResource, TextureLayout.ShaderResource);

    [Theory]
    [InlineData(GpuBackend.D3D12, float.PositiveInfinity)]
    [InlineData(GpuBackend.D3D12, float.NaN)]
    [InlineData(GpuBackend.Vulkan, float.PositiveInfinity)]
    [InlineData(GpuBackend.Vulkan, float.NaN)]
    public void OutputTransform_ForANonFiniteSceneValue_ShouldRenderWhite(GpuBackend backend, float sceneLuminance)
    {
        var display = Resolve(backend, sceneLuminance, 1.0f);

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
        var display = Resolve(backend, sceneLuminance, 1.0f);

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
        var display = Resolve(backend, sceneLuminance, 1.0f);

        display.Should().AllSatisfy(channel => channel.Should().BeLessThanOrEqualTo(DitherBound));
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void OutputTransform_ForAMeteredMiddleGray_ShouldRenderMiddleGray(GpuBackend backend)
    {
        var gain = PhysicalCamera.ExposureFromAverageLuminance(Photometry.LambertianLuminance(1.0f, 1.0f, Photometry.MiddleGrayReflectance));

        var display = Resolve(backend, Photometry.MiddleGrayReflectance, gain);

        display.Should().AllSatisfy(channel => channel.Should().BeInRange(DitherBound, 1.0f - DitherBound));
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private IReadOnlyList<float> Resolve(GpuBackend backend, float sceneLuminance, float gain)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var shaders = new ShaderLibrary(Path.Combine(AppContext.BaseDirectory, "Shaders"), backend);
        var scene = probe.CreateTexture(new TextureDesc(Size, Size, 1, Format.Rgba32Float, TextureUsage.ShaderResource | TextureUsage.CopyDest));
        var sceneTexels = Enumerable.Repeat(new Vector4(sceneLuminance, sceneLuminance, sceneLuminance, 1.0f), Size * Size).ToArray();
        probe.WriteTexture(scene, [MemoryMarshal.AsBytes(sceneTexels.AsSpan()).ToArray()]);
        var commands = device.BeginFrame();
        commands.Barrier([], [], [scene.TransitionTo(_pixelRead)]);
        device.EndFrame(commands);
        var sceneView = device.CreateShaderResourceView(scene.Handle, new TextureViewDesc(Format.Rgba32Float, 0, 1));
        var target = new ProbeRenderTarget(probe, new ProbeTargetSize(Size, Size, Format.Rgba8Unorm));
        var pipeline = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(shaders.Load("fullscreen_vs"), shaders.Load("output_ps"), [Format.Rgba8Unorm], CullMode.None, BlendMode.Opaque),
            "Output transform");
        var constants = new OutputConstants
        {
            SceneTextureIndex = sceneView.Value,
            Exposure = gain,
            InverseScreenSize = new Vector2(1.0f / Size)
        };

        var display = target.Draw(pipeline, constants);
        device.Release(pipeline);
        device.Release(sceneView);
        device.Release(scene.Handle);
        target.Release();
        return display.SelectMany(texel => new[] { texel.X, texel.Y, texel.Z }).ToList();
    }
}
