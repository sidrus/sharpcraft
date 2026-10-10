using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class ShadowPenumbraShaderTests(GpuDeviceFixture fixture)
{
    private const float CascadeRadius = 50.0f;
    private const float DepthRange = 200.0f;
    private const float ShadowMapSize = 2048.0f;

    private static readonly ShaderManifestEntry _penumbra = new("penumbra_cs", "Penumbra.hlsl", "CSMain", ShaderStage.Compute, []);

    public static TheoryData<GpuBackend, float> BlockerDistances { get; } = BackendTheoryData.CrossWith([0.25f, 1.0f, 8.0f, 30.0f]);

    [Theory]
    [MemberData(nameof(BlockerDistances))]
    public void PenumbraRadiusTexels_ForABlockerAtAKnownDistance_ShouldMatchTheSunsPenumbraWidth(GpuBackend backend, float blockerDistance)
    {
        var texelSize = 1.0f / ShadowMapSize;
        var expected = 0.5f * Photometry.SunPenumbraWidth(blockerDistance) / (2.0f * CascadeRadius) / texelSize;

        var radius = Render(backend, blockerDistance / DepthRange, texelSize);

        radius.Should().BeApproximately(expected, expected * 0.01f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void PenumbraRadiusTexels_WhenTheBlockerTouchesTheReceiver_ShouldVanish(GpuBackend backend)
    {
        var radius = Render(backend, depthDelta: 0.0f, texelSize: 1.0f / ShadowMapSize);

        radius.Should().Be(0.0f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private float Render(GpuBackend backend, float depthDelta, float texelSize)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_penumbra)), _penumbra.Name);

        var stored = new StorageReadback(device).Read((commands, output) =>
        {
            commands.SetPipeline(pipeline);
            commands.PushConstants(new PenumbraConstants(depthDelta, DepthRange, ShadowCascades.PenumbraScale(CascadeRadius), texelSize, output));
            commands.Dispatch(1, 1, 1);
        });
        device.Release(pipeline);
        return stored.X;
    }
}
