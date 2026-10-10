using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class TextureArrayTests(GpuDeviceFixture fixture)
{
    private const int LayerCount = 3;
    private const int DrawnLayer = 1;
    private const float DepthTolerance = 1e-6f;
    private const float ColorTolerance = 1f / 255f;
    private const int GroupSize = 64;

    private static readonly ShaderManifestEntry _depthQuadVertex = new("depth_quad_vs", "DepthQuad.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _depthQuadPixel = new("depth_quad_ps", "DepthQuad.hlsl", "PSMain", ShaderStage.Pixel, []);
    private static readonly ShaderManifestEntry _sampleArray = new("sample_array_cs", "SampleArray.hlsl", "CSMain", ShaderStage.Compute, []);
    private static readonly DepthTest _greaterWrite = new(Format.D32Float, DepthCompare.Greater, true);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void BeginRendering_WhenADepthOnlyPipelineDrawsIntoOneLayer_ShouldWriteOnlyThatLayer(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var area = new Rectangle(0, 0, _faker.Random.Int(1, 64), _faker.Random.Int(1, 64));
        var depth = _faker.Random.Float(0.01f, 0.99f);
        var target = probe.CreateTexture(new TextureDesc(area.Width, area.Height, 1, Format.D32Float, TextureUsage.DepthStencil | TextureUsage.CopySource, TextureDimension.Texture2D, LayerCount));
        var pipeline = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(probe.CompileShader(_depthQuadVertex), probe.CompileShader(_depthQuadPixel), [], CullMode.None, BlendMode.Opaque, _greaterWrite),
            "Depth-only quad");

        var commands = device.BeginFrame();
        commands.Barrier([], [], [target.TransitionTo(TextureState.DepthStencilWrite)]);
        for (var layer = 0; layer < LayerCount; layer++)
        {
            commands.BeginRendering(new RenderingDesc([], area, new DepthAttachment(target.Handle, LoadOp.Clear, StoreOp.Store, 0f, false, layer)));
            if (layer == DrawnLayer)
            {
                commands.SetPipeline(pipeline);
                commands.PushConstants(new DepthQuadConstants(Vector4.One, depth));
                commands.Draw(3, 1, 0, 0);
            }

            commands.EndRendering();
        }

        device.EndFrame(commands);
        var layers = Enumerable.Range(0, LayerCount)
            .Select(layer => probe.ReadTexture(target, new TextureRegion(0, 0, 0, area.Width, area.Height, layer)))
            .ToList();
        device.Release(pipeline);
        device.Release(target.Handle);

        var texelCount = area.Width * area.Height;
        layers[0].ShouldBeApproximately(Enumerable.Repeat(new Vector4(0f, 0f, 0f, 1f), texelCount).ToList(), DepthTolerance);
        layers[DrawnLayer].ShouldBeApproximately(Enumerable.Repeat(new Vector4(depth, 0f, 0f, 1f), texelCount).ToList(), DepthTolerance);
        layers[2].ShouldBeApproximately(Enumerable.Repeat(new Vector4(0f, 0f, 0f, 1f), texelCount).ToList(), DepthTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CreateShaderResourceView_WhenAnArrayViewSamplesEachLayer_ShouldReturnThatLayersColor(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var width = _faker.Random.Int(1, 16);
        var height = _faker.Random.Int(1, 16);
        var colors = Enumerable.Range(0, LayerCount)
            .Select(_ => _faker.Random.Bytes(4))
            .ToList();
        var texture = probe.CreateTexture(new TextureDesc(width, height, 1, Format.Rgba8Unorm, TextureUsage.ShaderResource | TextureUsage.CopyDest, TextureDimension.Texture2D, LayerCount));
        probe.WriteLayers(texture, colors
            .Select(color => (IReadOnlyList<byte[]>)[Enumerable.Repeat(color, width * height).SelectMany(texel => texel).ToArray()])
            .ToList());
        var view = device.CreateShaderResourceView(texture.Handle, new TextureViewDesc(Format.Rgba8Unorm, 0, 1, TextureViewDimension.Texture2DArray, 0, LayerCount));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_sampleArray)), _sampleArray.Name);

        var samples = new StorageBufferReadback(device).Read(LayerCount, (commands, output) =>
        {
            commands.Barrier([], [], [texture.TransitionTo(TextureState.ComputeRead)]);
            commands.SetPipeline(pipeline);
            commands.PushConstants(new SampleArrayConstants(view.Value, output.Value, LayerCount));
            commands.Dispatch(ComputeGroups.Count(LayerCount, GroupSize), 1, 1);
        });
        device.Release(pipeline);
        device.Release(view);
        device.Release(texture.Handle);

        var expected = colors
            .Select(color => new Vector4(color[0], color[1], color[2], color[3]) / byte.MaxValue)
            .ToList();
        samples.ShouldBeApproximately(expected, ColorTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }
}
