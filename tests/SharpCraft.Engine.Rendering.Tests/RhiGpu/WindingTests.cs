using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class WindingTests(GpuDeviceFixture fixture)
{
    private const float ColorTolerance = 1f / 255f;

    private static readonly ShaderManifestEntry _triangleVertex = new("triangle_vs", "Triangle.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _trianglePixel = new("triangle_ps", "Triangle.hlsl", "PSMain", ShaderStage.Pixel, []);
    private static readonly Vector2 _bottomLeft = new(-1f, -1f);
    private static readonly Vector2 _topLeft = new(-1f, 3f);
    private static readonly Vector2 _bottomRight = new(3f, -1f);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Draw_WhenTheTriangleIsClockwiseOnScreenUnderBackCulling_ShouldDrawIt(GpuBackend backend)
    {
        var color = CreateColor();

        var texels = DrawFullScreen(backend, new TriangleConstants(color, _bottomLeft, _topLeft, _bottomRight));

        texels.ShouldBeApproximately(Enumerable.Repeat(color, texels.Count).ToList(), ColorTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Draw_WhenTheTriangleIsCounterClockwiseOnScreenUnderBackCulling_ShouldCullIt(GpuBackend backend)
    {
        var texels = DrawFullScreen(backend, new TriangleConstants(CreateColor(), _bottomLeft, _bottomRight, _topLeft));

        texels.ShouldBeApproximately(Enumerable.Repeat(Vector4.Zero, texels.Count).ToList(), ColorTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private IReadOnlyList<Vector4> DrawFullScreen(GpuBackend backend, TriangleConstants triangle)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var target = new ProbeRenderTarget(probe, new ProbeTargetSize(_faker.Random.Int(1, 64), _faker.Random.Int(1, 64), Format.Rgba8Unorm));
        var pipeline = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(probe.CompileShader(_triangleVertex), probe.CompileShader(_trianglePixel), [Format.Rgba8Unorm], CullMode.Back, BlendMode.Opaque),
            "Triangle");

        var texels = target.Draw(pipeline, triangle);
        device.Release(pipeline);
        target.Release();
        return texels;
    }

    private Vector4 CreateColor() => new(_faker.Random.Float(0.1f, 1f), _faker.Random.Float(0.1f, 1f), _faker.Random.Float(0.1f, 1f), _faker.Random.Float(0.1f, 1f));
}
