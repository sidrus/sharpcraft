using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class R32FloatTests(GpuDeviceFixture fixture)
{
    private const float RelativeTolerance = 1e-6f;
    private const float Range = 1000f;
    private const int GroupSize = 8;

    private static readonly ShaderManifestEntry _copyTexture = new("copy_texture_cs", "CopyTexture.hlsl", "CSMain", ShaderStage.Compute, []);
    private static readonly ShaderManifestEntry _incrementStorage = new("increment_storage_cs", "IncrementStorage.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void BeginRendering_WhenAnR32FloatAttachmentClears_ShouldReadBackTheClearValueInRed(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var width = _faker.Random.Int(1, 64);
        var height = _faker.Random.Int(1, 64);
        var value = _faker.Random.Float(-Range, Range);
        var target = probe.CreateTexture(new TextureDesc(width, height, 1, Format.R32Float, TextureUsage.RenderTarget | TextureUsage.CopySource));

        var commands = device.BeginFrame();
        commands.Barrier([], [], [target.TransitionTo(TextureState.RenderTarget)]);
        commands.BeginRendering(new RenderingDesc([new ColorAttachment(target.Handle, LoadOp.Clear, StoreOp.Store, new Vector4(value, 0f, 0f, 1f))], new Rectangle(0, 0, width, height)));
        commands.EndRendering();
        device.EndFrame(commands);
        var texels = probe.ReadTexture(target, new TextureRegion(0, 0, 0, width, height));
        device.Release(target.Handle);

        texels.ShouldBeApproximately(Enumerable.Repeat(new Vector4(value, 0f, 0f, 1f), width * height).ToList(), CalculateTolerance([value]));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CreateShaderResourceView_WhenAnR32FloatTextureIsReadThroughItsBindlessIndex_ShouldReturnTheUploadedValues(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var width = _faker.Random.Int(1, 70);
        var height = _faker.Random.Int(1, 40);
        var values = Enumerable.Range(0, width * height)
            .Select(_ => _faker.Random.Float(-Range, Range))
            .ToArray();
        var source = probe.CreateTexture(new TextureDesc(width, height, 1, Format.R32Float, TextureUsage.ShaderResource | TextureUsage.CopyDest));
        var output = probe.CreateTexture(new TextureDesc(width, height, 1, Format.Rgba32Float, TextureUsage.UnorderedAccess | TextureUsage.CopySource));
        var sourceView = device.CreateShaderResourceView(source.Handle, new TextureViewDesc(Format.R32Float, 0, 1));
        var outputView = device.CreateUnorderedAccessView(output.Handle, new TextureViewDesc(Format.Rgba32Float, 0, 1));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_copyTexture)), _copyTexture.Name);

        probe.WriteTexture(source, [MemoryMarshal.AsBytes(values.AsSpan()).ToArray()]);
        var commands = device.BeginFrame();
        commands.Barrier([], [], [source.TransitionTo(TextureState.ComputeRead), output.TransitionTo(TextureState.ComputeWrite)]);
        commands.SetPipeline(pipeline);
        commands.PushConstants(new CopyTextureConstants(sourceView.Value, outputView.Value, (uint)width, (uint)height));
        commands.Dispatch(ComputeGroups.Count(width, GroupSize), ComputeGroups.Count(height, GroupSize), 1);
        device.EndFrame(commands);
        var texels = probe.ReadTexture(output, new TextureRegion(0, 0, 0, width, height));
        device.Release(sourceView);
        device.Release(outputView);
        device.Release(source.Handle);
        device.Release(output.Handle);

        var expected = values
            .Select(value => new Vector4(value, 0f, 0f, 1f))
            .ToList();
        texels.ShouldBeApproximately(expected, CalculateTolerance(values));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CreateUnorderedAccessView_WhenAShaderLoadsAndStoresAnR32FloatTexture_ShouldReadBackEveryValuePlusOne(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var width = _faker.Random.Int(1, 70);
        var height = _faker.Random.Int(1, 40);
        var values = Enumerable.Range(0, width * height)
            .Select(_ => _faker.Random.Float(-Range, Range))
            .ToArray();
        var texture = probe.CreateTexture(new TextureDesc(width, height, 1, Format.R32Float, TextureUsage.UnorderedAccess | TextureUsage.CopyDest | TextureUsage.CopySource));
        var view = device.CreateUnorderedAccessView(texture.Handle, new TextureViewDesc(Format.R32Float, 0, 1));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_incrementStorage)), _incrementStorage.Name);

        probe.WriteTexture(texture, [MemoryMarshal.AsBytes(values.AsSpan()).ToArray()]);
        var commands = device.BeginFrame();
        commands.Barrier([], [], [texture.TransitionTo(TextureState.ComputeWrite)]);
        commands.SetPipeline(pipeline);
        commands.PushConstants(new IncrementStorageConstants(view.Value, (uint)width, (uint)height));
        commands.Dispatch(ComputeGroups.Count(width, GroupSize), ComputeGroups.Count(height, GroupSize), 1);
        device.EndFrame(commands);
        var texels = probe.ReadTexture(texture, new TextureRegion(0, 0, 0, width, height));
        device.Release(view);
        device.Release(texture.Handle);

        var expected = values
            .Select(value => new Vector4(value + 1f, 0f, 0f, 1f))
            .ToList();
        texels.ShouldBeApproximately(expected, CalculateTolerance(values));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static float CalculateTolerance(IReadOnlyList<float> values) =>
        RelativeTolerance * values.Max(value => MathF.Abs(value) + 1f);
}
