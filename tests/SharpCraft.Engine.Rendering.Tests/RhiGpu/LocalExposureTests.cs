using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class LocalExposureTests(GpuDeviceFixture fixture)
{
    private const float MinimumLuminance = 1e-4f;
    private const float LevelTolerance = 1e-2f;
    private const float FrameTolerance = 2e-2f;
    private const float GainTolerance = 1e-4f;
    private const float BaseLayerTolerance = 1e-3f;
    private const float MinimumGain = 0.5f;
    private const float MaximumGain = 2.0f;
    private const float EdgeStop = 1.0f;

    private static readonly ShaderManifestEntry _gain = new("local_exposure_gain_cs", "LocalExposureGain.hlsl", "CSMain", ShaderStage.Compute, []);
    private static readonly ShaderManifestEntry _baseLayer = new("base_layer_sample_cs", "BaseLayerSample.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForAUniformScene_ShouldStoreItsLogLuminanceInEveryTexelOfEveryLevel(GpuBackend backend)
    {
        var size = new Extent2D(_faker.Random.Int(2, 96), _faker.Random.Int(2, 96));
        var luminance = (float)(Half)MathF.Pow(2.0f, _faker.Random.Float(-16.0f, 13.0f));

        var levels = new LogLuminancePyramidCapture(fixture.GetDevice(backend)).Render(size, (_, _) => luminance);

        var expected = MathF.Log2(MathF.Max(luminance, MinimumLuminance));
        levels.SelectMany(level => level).Should().AllSatisfy(value => value.Should().BeApproximately(expected, LevelTolerance));
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForASceneSplitIntoTwoHalves_ShouldStoreTheMeanOfTheirLogLuminancesInTheFrameLevel(GpuBackend backend)
    {
        var size = new Extent2D(1 << _faker.Random.Int(2, 7), 1 << _faker.Random.Int(1, 7));
        var left = (float)(Half)_faker.Random.Float(1e-3f, 1e4f);
        var right = (float)(Half)_faker.Random.Float(1e-3f, 1e4f);

        var levels = new LogLuminancePyramidCapture(fixture.GetDevice(backend)).Render(size, (x, _) => x < size.Width / 2 ? left : right);

        levels[^1].Should().ContainSingle().Which.Should().BeApproximately((MathF.Log2(left) + MathF.Log2(right)) / 2.0f, FrameTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CalculateLocalExposureGain_ForAnyInputs_ShouldMatchTheLegacyGain(GpuBackend backend)
    {
        var regionLog = _faker.Random.Float(-12.0f, 12.0f);
        var inputs = new LocalExposureGainConstants(
            regionLog,
            regionLog + _faker.Random.Float(-1.0f, 1.0f),
            regionLog + _faker.Random.Float(-2.0f, 2.0f),
            _faker.Random.Float(0.0f, 1.0f),
            0);

        var gain = RenderGain(backend, inputs);

        gain.Should().BeApproximately(CalculateLegacyGain(inputs), GainTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12, 1.0f)]
    [InlineData(GpuBackend.D3D12, -1.0f)]
    [InlineData(GpuBackend.Vulkan, 1.0f)]
    [InlineData(GpuBackend.Vulkan, -1.0f)]
    public void CalculateLocalExposureGain_WhenTheRegionIsFarFromTheFrame_ShouldClampTheGain(GpuBackend backend, float direction)
    {
        var regionLog = _faker.Random.Float(-12.0f, 12.0f);
        var inputs = new LocalExposureGainConstants(
            regionLog,
            regionLog + (direction * _faker.Random.Float(2.0f, 8.0f)),
            regionLog + _faker.Random.Float(-0.5f, 0.5f),
            _faker.Random.Float(0.6f, 1.0f),
            0);
        var unclamped = MathF.Pow(2.0f, (inputs.FrameLog - inputs.RegionLog) * inputs.Strength);

        var gain = RenderGain(backend, inputs);

        unclamped.Should().NotBeInRange(MinimumGain, MaximumGain);
        gain.Should().BeApproximately(CalculateLegacyGain(inputs), GainTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SampleBaseLayer_OverAUniformRegion_ShouldReturnTheRegionValue(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var desc = new TextureDesc(_faker.Random.Int(1, 64), _faker.Random.Int(1, 64), 1, Format.R16Float, TextureUsage.ShaderResource | TextureUsage.CopyDest);
        var value = (Half)_faker.Random.Float(-13.0f, 13.0f);
        var region = probe.CreateTexture(desc);
        probe.WriteTexture(region, [CreateUniformTexels(desc, value)]);
        var view = device.CreateShaderResourceView(region.Handle, new TextureViewDesc(Format.R16Float, 0, 1));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_baseLayer)), _baseLayer.Name);
        var uv = new Vector2(_faker.Random.Float(0.0f, 1.0f), _faker.Random.Float(0.0f, 1.0f));

        var stored = new StorageReadback(device).Read((commands, output) =>
        {
            commands.Barrier([], [], [region.TransitionTo(TextureState.ComputeRead)]);
            commands.SetPipeline(pipeline);
            commands.PushConstants(new BaseLayerSampleConstants(uv, view.Value, output));
            commands.Dispatch(1, 1, 1);
        });

        device.Release(pipeline);
        device.Release(view);
        device.Release(region.Handle);
        stored.X.Should().BeApproximately((float)value, BaseLayerTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static float CalculateLegacyGain(LocalExposureGainConstants inputs)
    {
        var gain = Math.Clamp(MathF.Pow(2.0f, (inputs.FrameLog - inputs.RegionLog) * inputs.Strength), MinimumGain, MaximumGain);
        var edge = (inputs.PixelLog - inputs.RegionLog) / EdgeStop;
        return float.Lerp(1.0f, gain, MathF.Exp(-edge * edge));
    }

    private static byte[] CreateUniformTexels(TextureDesc desc, Half value)
    {
        var texels = new Half[desc.Width * desc.Height];
        Array.Fill(texels, value);
        return MemoryMarshal.AsBytes(texels.AsSpan()).ToArray();
    }

    private float RenderGain(GpuBackend backend, LocalExposureGainConstants inputs)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_gain)), _gain.Name);

        var stored = new StorageReadback(device).Read((commands, output) =>
        {
            commands.SetPipeline(pipeline);
            commands.PushConstants(inputs with { OutputIndex = output });
            commands.Dispatch(1, 1, 1);
        });
        device.Release(pipeline);
        return stored.X;
    }
}
