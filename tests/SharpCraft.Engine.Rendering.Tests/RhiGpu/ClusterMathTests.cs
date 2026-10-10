using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class ClusterMathTests(GpuDeviceFixture fixture)
{
    private const int SampleCount = 16;
    private const float RelativeTolerance = 1e-4f;
    private const float AbsoluteTolerance = 1e-6f;

    private static readonly ShaderManifestEntry _index = new("cluster_index_cs", "ClusterMath.hlsl", "CSIndex", ShaderStage.Compute, []);
    private static readonly ShaderManifestEntry _minimum = new("cluster_minimum_cs", "ClusterMath.hlsl", "CSMinimum", ShaderStage.Compute, []);
    private static readonly ShaderManifestEntry _maximum = new("cluster_maximum_cs", "ClusterMath.hlsl", "CSMaximum", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void ClusterIndex_ForFakerPixelsAndDepths_ShouldMatchTheCpuGrid(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var pipeline = CreatePipeline(device, _index);
        var samples = Enumerable.Range(0, SampleCount)
            .Select(_ => CreateIndexSample())
            .ToList();

        var indices = samples
            .Select(sample => Run(device, pipeline, sample).X)
            .ToList();
        device.Release(pipeline);

        indices.Should().Equal(samples.Select(sample => (float)ClusterGrid.FindClusterIndex(sample.Pixel, sample.ViewZ, new Extent2D((int)sample.ScreenSize.X, (int)sample.ScreenSize.Y))));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void ClusterBounds_ForFakerClusters_ShouldMatchTheCpuGrid(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var minimum = CreatePipeline(device, _minimum);
        var maximum = CreatePipeline(device, _maximum);
        var samples = Enumerable.Range(0, SampleCount)
            .Select(_ => new ClusterMathConstants(
                Vector2.Zero,
                Vector2.Zero,
                new Vector2(_faker.Random.Float(0.2f, 2f), _faker.Random.Float(0.2f, 2f)),
                0f,
                (uint)_faker.Random.Int(0, ClusterGrid.ClusterCount - 1),
                0))
            .ToList();

        var bounds = samples
            .Select(sample => new ClusterBounds(Truncate(Run(device, minimum, sample)), Truncate(Run(device, maximum, sample))))
            .ToList();
        device.Release(minimum);
        device.Release(maximum);

        var expected = samples
            .Select(sample => ClusterGrid.CalculateBounds((int)sample.Cluster, sample.TanHalfFov))
            .ToList();
        for (var sample = 0; sample < samples.Count; sample++)
        {
            ShouldBeRelativelyClose(bounds[sample].Min, expected[sample].Min);
            ShouldBeRelativelyClose(bounds[sample].Max, expected[sample].Max);
        }

        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static PipelineHandle CreatePipeline(IGpuDevice device, ShaderManifestEntry entry) =>
        device.CreateComputePipeline(new ComputePipelineDesc(new GpuProbe(device).CompileShader(entry)), entry.Name);

    private static Vector4 Run(IGpuDevice device, PipelineHandle pipeline, ClusterMathConstants constants) =>
        new StorageReadback(device).Read((commands, output) =>
        {
            commands.SetPipeline(pipeline);
            commands.PushConstants(constants with { OutputIndex = output });
            commands.Dispatch(1, 1, 1);
        });

    private static Vector3 Truncate(Vector4 value) => new(value.X, value.Y, value.Z);

    private static void ShouldBeRelativelyClose(Vector3 actual, Vector3 expected)
    {
        actual.X.Should().BeApproximately(expected.X, ToleranceOf(expected.X));
        actual.Y.Should().BeApproximately(expected.Y, ToleranceOf(expected.Y));
        actual.Z.Should().BeApproximately(expected.Z, ToleranceOf(expected.Z));
    }

    private static float ToleranceOf(float expected) => MathF.Max(MathF.Abs(expected) * RelativeTolerance, AbsoluteTolerance);

    private ClusterMathConstants CreateIndexSample()
    {
        var screen = new Vector2(_faker.Random.Int(64, 4096), _faker.Random.Int(64, 4096));
        return new ClusterMathConstants(
            new Vector2(_faker.Random.Float(0f, screen.X - 1f), _faker.Random.Float(0f, screen.Y - 1f)),
            screen,
            Vector2.Zero,
            -_faker.Random.Float(0f, ClusterGrid.FarDepth * 1.5f),
            0,
            0);
    }
}
