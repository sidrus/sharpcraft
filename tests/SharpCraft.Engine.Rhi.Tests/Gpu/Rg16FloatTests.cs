using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class Rg16FloatTests(GpuDeviceFixture fixture)
{
    private const float Tolerance = 1e-3f;
    private const int GroupSize = 8;

    private static readonly ShaderManifestEntry _copyTexture = new("copy_texture_cs", "CopyTexture.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void BeginRendering_WhenAnRg16FloatAttachmentClears_ShouldReadBackTheClearValueInRedAndGreen(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var width = _faker.Random.Int(1, 64);
        var height = _faker.Random.Int(1, 64);
        var clear = new Vector4(_faker.Random.Float(), _faker.Random.Float(), 0f, 1f);
        var target = probe.CreateTexture(new TextureDesc(width, height, 1, Format.Rg16Float, TextureUsage.RenderTarget | TextureUsage.CopySource));

        var commands = device.BeginFrame();
        commands.Barrier([], [], [target.TransitionTo(TextureState.RenderTarget)]);
        commands.BeginRendering(new RenderingDesc([new ColorAttachment(target.Handle, LoadOp.Clear, StoreOp.Store, clear)], new Rectangle(0, 0, width, height)));
        commands.EndRendering();
        device.EndFrame(commands);
        var texels = probe.ReadTexture(target, new TextureRegion(0, 0, 0, width, height));
        device.Release(target.Handle);

        texels.ShouldBeApproximately(Enumerable.Repeat(clear, width * height).ToList(), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CreateShaderResourceView_WhenAnRg16FloatTextureIsReadThroughItsBindlessIndex_ShouldReturnTheUploadedValues(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var width = _faker.Random.Int(1, 70);
        var height = _faker.Random.Int(1, 40);
        var channels = Enumerable.Range(0, width * height * 2)
            .Select(_ => (Half)_faker.Random.Float(-10f, 10f))
            .ToArray();
        var source = probe.CreateTexture(new TextureDesc(width, height, 1, Format.Rg16Float, TextureUsage.ShaderResource | TextureUsage.CopyDest));
        var output = probe.CreateTexture(new TextureDesc(width, height, 1, Format.Rgba32Float, TextureUsage.UnorderedAccess | TextureUsage.CopySource));
        var sourceView = device.CreateShaderResourceView(source.Handle, new TextureViewDesc(Format.Rg16Float, 0, 1));
        var outputView = device.CreateUnorderedAccessView(output.Handle, new TextureViewDesc(Format.Rgba32Float, 0, 1));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_copyTexture)), _copyTexture.Name);

        probe.WriteTexture(source, [MemoryMarshal.AsBytes(channels.AsSpan()).ToArray()]);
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

        var expected = channels
            .Chunk(2)
            .Select(texel => new Vector4((float)texel[0], (float)texel[1], 0f, 1f))
            .ToList();
        texels.ShouldBeApproximately(expected, Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }
}
