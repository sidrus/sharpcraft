using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class PointLightFalloffTests(GpuDeviceFixture fixture)
{
    private const int SampleCount = 32;
    private const float RelativeTolerance = 1e-4f;
    private const float AbsoluteTolerance = 1e-6f;

    private static readonly ShaderManifestEntry _falloff = new("point_light_falloff_cs", "PointLightFalloff.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void PointLightRadiance_ForFakerDistancesAndRanges_ShouldMatchTheCpuFalloff(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(new GpuProbe(device).CompileShader(_falloff)), _falloff.Name);
        var samples = Enumerable.Range(0, SampleCount)
            .Select(_ => CreateSample())
            .ToList();

        var radiances = samples
            .Select(sample => Run(device, pipeline, sample))
            .ToList();
        device.Release(pipeline);

        for (var sample = 0; sample < samples.Count; sample++)
        {
            var expected = PointLightFalloff.Calculate(samples[sample].Distance, samples[sample].Range);
            radiances[sample].Should().BeApproximately(expected, MathF.Max(expected * RelativeTolerance, AbsoluteTolerance));
        }

        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static float Run(IGpuDevice device, PipelineHandle pipeline, PointLightFalloffConstants constants) =>
        new StorageReadback(device).Read((commands, output) =>
        {
            commands.SetPipeline(pipeline);
            commands.PushConstants(constants with { OutputIndex = output });
            commands.Dispatch(1, 1, 1);
        }).X;

    private PointLightFalloffConstants CreateSample()
    {
        var range = _faker.Random.Float(0.5f, 50.0f);
        return new PointLightFalloffConstants(_faker.Random.Float(0.0f, range * 1.2f), range, 0);
    }
}
