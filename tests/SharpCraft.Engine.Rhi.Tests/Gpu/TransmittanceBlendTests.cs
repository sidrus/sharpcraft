using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class TransmittanceBlendTests(GpuDeviceFixture fixture)
{
    private const float Tolerance = 2e-3f;

    private static readonly ShaderManifestEntry _fillColorVertex = new("fill_color_vs", "FillColor.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _fillColorPixel = new("fill_color_ps", "FillColor.hlsl", "PSMain", ShaderStage.Pixel, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Draw_WhenThePipelineBlendsByTransmittance_ShouldAddTheSourceToTheDestinationTimesSourceAlpha(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var width = _faker.Random.Int(1, 64);
        var height = _faker.Random.Int(1, 64);
        var destination = new Vector4(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float());
        var alpha = _faker.Random.Float();
        var source = new Vector4(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), alpha);
        var target = probe.CreateTexture(new TextureDesc(width, height, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.CopySource));
        var pipeline = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(probe.CompileShader(_fillColorVertex), probe.CompileShader(_fillColorPixel), [Format.Rgba16Float], CullMode.None, BlendMode.Transmittance),
            "Transmittance blend");

        var commands = device.BeginFrame();
        commands.Barrier([], [], [target.TransitionTo(TextureState.RenderTarget)]);
        commands.BeginRendering(new RenderingDesc([new ColorAttachment(target.Handle, LoadOp.Clear, StoreOp.Store, destination)], new Rectangle(0, 0, width, height)));
        commands.SetPipeline(pipeline);
        commands.PushConstants(new FillColorConstants(source));
        commands.Draw(3, 1, 0, 0);
        commands.EndRendering();
        device.EndFrame(commands);
        var texels = probe.ReadTexture(target, new TextureRegion(0, 0, 0, width, height));
        device.Release(target.Handle);
        device.Release(pipeline);

        texels.ShouldBeApproximately(Enumerable.Repeat(source + (destination * alpha), width * height).ToList(), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }
}
