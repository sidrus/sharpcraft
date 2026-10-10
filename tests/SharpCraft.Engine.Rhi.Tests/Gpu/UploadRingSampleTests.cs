using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class UploadRingSampleTests(GpuDeviceFixture fixture)
{
    private const float Tolerance = 1e-5f;
    private const int GroupSize = 8;

    private static readonly ShaderManifestEntry _copyTexture = new("copy_texture_cs", "CopyTexture.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CopyBufferToTexture_WhenTheTextureIsReadThroughItsBindlessIndex_ShouldReturnTheUploadedTexels(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var width = _faker.Random.Int(1, 70);
        var height = _faker.Random.Int(1, 40);
        var bytes = _faker.Random.Bytes(width * height * 4);
        var source = probe.CreateTexture(new TextureDesc(width, height, 1, Format.Rgba8Unorm, TextureUsage.ShaderResource | TextureUsage.CopyDest));
        var output = probe.CreateTexture(new TextureDesc(width, height, 1, Format.Rgba32Float, TextureUsage.UnorderedAccess | TextureUsage.CopySource));
        var sourceView = device.CreateShaderResourceView(source.Handle, new TextureViewDesc(Format.Rgba8Unorm, 0, 1));
        var outputView = device.CreateUnorderedAccessView(output.Handle, new TextureViewDesc(Format.Rgba32Float, 0, 1));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_copyTexture)), _copyTexture.Name);

        probe.WriteTexture(source, [bytes]);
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

        var expected = bytes
            .Chunk(4)
            .Select(texel => new Vector4(texel[0], texel[1], texel[2], texel[3]) / 255f)
            .ToList();
        texels.ShouldBeApproximately(expected, Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }
}
