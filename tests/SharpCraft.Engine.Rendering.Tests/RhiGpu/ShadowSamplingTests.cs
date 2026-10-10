using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class ShadowSamplingTests(GpuDeviceFixture fixture)
{
    private const int ConstantBufferAlignment = 256;
    private const float NormalOffsetPerSplitMeter = 0.0016f;
    private const float LitPatchDistance = 8.0f;

    private static readonly ShaderManifestEntry _shadowSample = new("shadow_sample_cs", "ShadowSample.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CalcShadowCsm_ForGroundUnderTheBlock_ShouldBeShadowed(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new ShadowScene(device, _faker.Random.Float(30.0f, 80.0f));

        var shadow = Sample(device, scene, new GroundPatch(Vector3.Zero, scene.SelectCascade(Vector3.Zero), 3, 0.3f));

        shadow.Lowest.Should().BeGreaterThanOrEqualTo(0.95f);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CalcShadowCsm_ForGroundFarFromTheBlock_ShouldBeLit(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new ShadowScene(device, _faker.Random.Float(30.0f, 80.0f));
        var center = scene.Beside * LitPatchDistance;

        var shadow = Sample(device, scene, new GroundPatch(center, scene.SelectCascade(center), 12, 0.29f));

        shadow.Highest.Should().BeLessThanOrEqualTo(0.05f);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CalcShadowCsm_ForFlatGroundLitAt45Degrees_ShouldShowNoAcne(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new ShadowScene(device, 45.0f);
        var center = scene.Beside * LitPatchDistance;

        var shadow = Sample(device, scene, new GroundPatch(center, scene.SelectCascade(center), 24, 0.137f));

        shadow.Highest.Should().BeLessThanOrEqualTo(0.05f);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CalcShadowCsm_OutsideEveryCascade_ShouldBeLit(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new ShadowScene(device, _faker.Random.Float(30.0f, 80.0f));
        var center = new Vector3(_faker.Random.Float(1000.0f, 2000.0f), 0.0f, _faker.Random.Float(1000.0f, 2000.0f));

        var shadow = Sample(device, scene, new GroundPatch(center, ShadowMapSettings.CascadeCount - 1, 1, 0.0f));

        shadow.Highest.Should().Be(0.0f);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static (float Lowest, float Highest) Sample(IGpuDevice device, ShadowScene scene, GroundPatch patch)
    {
        var probe = new GpuProbe(device);
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_shadowSample)), _shadowSample.Name);
        using var map = new ShadowMap(device);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(Path.Combine(AppContext.BaseDirectory, "Shaders"), device.Backend));
        using var executor = new RenderGraphExecutor(device);
        var cascades = scene.Cascades;
        var normalOffset = cascades.SplitDepths[patch.Cascade] * NormalOffsetPerSplitMeter;
        var constants = new ShadowSampleConstants(
            cascades.LightSpaceMatrices[patch.Cascade],
            patch.Center + (Vector3.UnitY * normalOffset),
            (uint)patch.Cascade,
            Vector3.UnitY,
            cascades.PenumbraScales[patch.Cascade],
            scene.ToSun,
            cascades.DepthRanges[patch.Cascade],
            1.0f / ShadowMapSettings.MapSize,
            patch.GridSpacing,
            (uint)patch.GridCount,
            map.View.Value);

        var stored = new StorageReadback(device).Read((commands, output) =>
        {
            var graph = new RenderGraph();
            var shadowMap = scene.AddPasses(graph, pipelines, map);
            var allocation = device.AllocateUpload(Marshal.SizeOf<ShadowSampleConstants>(), ConstantBufferAlignment);
            MemoryMarshal.Write(allocation.Span, in constants);
            graph.AddPass(
                "Shadow sample",
                pass =>
                {
                    pass.ReadTexture(shadowMap, BarrierSync.ComputeShading);
                    pass.MarkSideEffects();
                },
                context =>
                {
                    context.Commands.SetPipeline(pipeline);
                    context.Commands.SetConstantBuffer(allocation);
                    context.Commands.PushConstants(output);
                    context.Commands.Dispatch(1, 1, 1);
                });
            executor.Execute(graph, commands);
        });
        device.Release(pipeline);
        return (stored.X, stored.Y);
    }
}
