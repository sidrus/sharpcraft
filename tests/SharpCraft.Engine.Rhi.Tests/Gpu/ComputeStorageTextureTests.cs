using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class ComputeStorageTextureTests(GpuDeviceFixture fixture)
{
    private const float Tolerance = 1e-4f;
    private const int GroupSize = 8;

    private static readonly ShaderManifestEntry _writePattern = new("write_pattern_cs", "WritePattern.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Dispatch_WhenTheShaderWritesThroughTheUnorderedAccessView_ShouldReadBackEveryTexel(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var width = _faker.Random.Int(1, 40);
        var height = _faker.Random.Int(1, 40);
        var offset = _faker.Random.Float(-100f, 100f);
        var output = probe.CreateTexture(new TextureDesc(width, height, 1, Format.Rgba32Float, TextureUsage.UnorderedAccess | TextureUsage.CopySource));
        var outputView = device.CreateUnorderedAccessView(output.Handle, new TextureViewDesc(Format.Rgba32Float, 0, 1));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_writePattern)), _writePattern.Name);

        var commands = device.BeginFrame();
        commands.Barrier([], [], [output.TransitionTo(TextureState.ComputeWrite)]);
        commands.SetPipeline(pipeline);
        commands.PushConstants(new WritePatternConstants(outputView.Value, (uint)width, (uint)height, offset));
        commands.Dispatch(ComputeGroups.Count(width, GroupSize), ComputeGroups.Count(height, GroupSize), 1);
        device.EndFrame(commands);
        var texels = probe.ReadTexture(output, new TextureRegion(0, 0, 0, width, height));
        device.Release(outputView);
        device.Release(output.Handle);

        var expected = Enumerable.Range(0, height)
            .SelectMany(y => Enumerable.Range(0, width).Select(x => new Vector4(x + offset, y + offset, x * y, 1f)))
            .ToList();
        texels.ShouldBeApproximately(expected, Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }
}
