using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class PointLightFalloffTests(GpuDeviceFixture fixture)
{
    private const float MaxNearDistance = 2.0f;
    private const float MinFarRange = 1000.0f;
    private const float FloatTolerance = 1e-4f;
    private const float MinDistance = 0.01f;
    private const float RangeEdgeTolerance = 1e-9f;

    private static readonly ShaderManifestEntry _falloff = new("point_light_falloff_cs", "PointLightFalloff.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void PointLightRadiance_WhenTheDistanceEqualsTheRange_ShouldBeZero(GpuBackend backend)
    {
        var range = _faker.Random.Float(0.5f, 50.0f);

        var radiances = RunAll(backend, [new PointLightFalloffConstants(range, range, 0)]);

        radiances[0].Should().BeApproximately(0.0f, RangeEdgeTolerance);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void PointLightRadiance_WhenTheDistanceIsBeyondTheRange_ShouldBeZero(GpuBackend backend)
    {
        var range = _faker.Random.Float(0.5f, 50.0f);
        var distance = range * _faker.Random.Float(1.01f, 4.0f);

        var radiances = RunAll(backend, [new PointLightFalloffConstants(distance, range, 0)]);

        radiances.Should().Equal(0.0f);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void PointLightRadiance_WhenTheRangeIsFarLargerThanTheDistance_ShouldFallByAboutFourWhenTheDistanceDoubles(GpuBackend backend)
    {
        var distance = _faker.Random.Float(0.1f, MaxNearDistance);
        var range = _faker.Random.Float(MinFarRange, 5000.0f);
        var window = 2.0f * MaxNearDistance / MinFarRange;
        var windowLoss = 1.0f - MathF.Pow(1.0f - MathF.Pow(window, 4.0f), 2.0f);

        var radiances = RunAll(backend, [new PointLightFalloffConstants(distance, range, 0), new PointLightFalloffConstants(2.0f * distance, range, 0)]);

        (radiances[0] / radiances[1]).Should().BeApproximately(4.0f, (4.0f * windowLoss) + FloatTolerance);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void PointLightRadiance_WhenTheDistanceIsZero_ShouldClampToTheOneCentimeterFloor(GpuBackend backend)
    {
        var range = _faker.Random.Float(0.5f, 50.0f);

        var radiances = RunAll(backend, [new PointLightFalloffConstants(0.0f, range, 0)]);

        radiances[0].Should().BeApproximately(1.0f / (MinDistance * MinDistance), 1e-2f);
    }

    private IReadOnlyList<float> RunAll(GpuBackend backend, IReadOnlyList<PointLightFalloffConstants> samples)
    {
        var device = fixture.GetDevice(backend);
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(new GpuProbe(device).CompileShader(_falloff)), _falloff.Name);
        var radiances = samples
            .Select(sample => Run(device, pipeline, sample))
            .ToList();
        device.Release(pipeline);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
        return radiances;
    }

    private static float Run(IGpuDevice device, PipelineHandle pipeline, PointLightFalloffConstants constants) =>
        new StorageReadback(device).Read((commands, output) =>
        {
            commands.SetPipeline(pipeline);
            commands.PushConstants(constants with { OutputIndex = output });
            commands.Dispatch(1, 1, 1);
        }).X;
}
