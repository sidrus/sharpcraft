using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class ScreenOrientationTests(GpuDeviceFixture fixture)
{
    private const float ColorTolerance = 1f / 255f;
    private const float MappingTolerance = 1e-6f;

    private static readonly ShaderManifestEntry _triangleVertex = new("triangle_vs", "Triangle.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _trianglePixel = new("triangle_ps", "Triangle.hlsl", "PSMain", ShaderStage.Pixel, []);
    private static readonly ShaderManifestEntry _screenMapping = new("screen_mapping_cs", "ScreenMapping.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Draw_WhenTheTriangleCoversOnlyPositiveNdcY_ShouldLightTheTopRows(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var width = _faker.Random.Int(1, 64);
        var height = _faker.Random.Int(1, 32) * 2;
        var clear = CreateColor();
        var color = CreateColor();
        var target = new ProbeRenderTarget(probe, new ProbeTargetSize(width, height, Format.Rgba8Unorm)) { ClearColor = clear };
        var pipeline = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(probe.CompileShader(_triangleVertex), probe.CompileShader(_trianglePixel), [Format.Rgba8Unorm], CullMode.None, BlendMode.Opaque),
            "Triangle");

        var texels = target.Draw(pipeline, new TriangleConstants(color, new Vector2(-1f, 0f), new Vector2(3f, 0f), new Vector2(-1f, 2f)));
        device.Release(pipeline);
        target.Release();

        var expected = Enumerable.Range(0, height)
            .SelectMany(row => Enumerable.Repeat(row < height / 2 ? color : clear, width))
            .ToList();
        texels.ShouldBeApproximately(expected, ColorTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void NdcToScreenUv_OfScreenUvToNdc_ShouldReturnTheUv(GpuBackend backend)
    {
        var uv = new Vector2(_faker.Random.Float(), _faker.Random.Float());

        var mapped = MapUv(backend, uv);

        new[] { new Vector4(mapped.X, mapped.Y, 0f, 0f) }.ShouldBeApproximately([new Vector4(uv, 0f, 0f)], MappingTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void ScreenUvToNdc_AtTheTopLeftUv_ShouldReturnTheTopLeftNdc(GpuBackend backend)
    {
        var mapped = MapUv(backend, Vector2.Zero);

        new[] { new Vector4(mapped.Z, mapped.W, 0f, 0f) }.ShouldBeApproximately([new Vector4(-1f, 1f, 0f, 0f)], MappingTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private Vector4 MapUv(GpuBackend backend, Vector2 uv)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_screenMapping)), _screenMapping.Name);

        var mapped = new StorageReadback(device).Read((commands, output) =>
        {
            commands.SetPipeline(pipeline);
            commands.PushConstants(new ScreenMappingConstants(uv, output));
            commands.Dispatch(1, 1, 1);
        });
        device.Release(pipeline);
        return mapped;
    }

    private Vector4 CreateColor() => new(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float());
}
