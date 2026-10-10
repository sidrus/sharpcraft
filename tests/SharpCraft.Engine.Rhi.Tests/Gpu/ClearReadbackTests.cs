using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class ClearReadbackTests(GpuDeviceFixture fixture)
{
    private const float Tolerance = 1f / 255f;

    private static readonly ShaderManifestEntry _fillColorVertex = new("fill_color_vs", "FillColor.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _fillColorPixel = new("fill_color_ps", "FillColor.hlsl", "PSMain", ShaderStage.Pixel, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void BeginRendering_WhenTheAttachmentClears_ShouldReadBackTheClearColor(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var width = _faker.Random.Int(1, 64);
        var height = _faker.Random.Int(1, 64);
        var color = new Vector4(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float());
        var target = probe.CreateTexture(new TextureDesc(width, height, 1, Format.Rgba8Unorm, TextureUsage.RenderTarget | TextureUsage.CopySource));

        var commands = device.BeginFrame();
        commands.Barrier([], [], [target.TransitionTo(TextureState.RenderTarget)]);
        commands.BeginRendering(new RenderingDesc([new ColorAttachment(target.Handle, LoadOp.Clear, StoreOp.Store, color)], new Rectangle(0, 0, width, height)));
        commands.EndRendering();
        device.EndFrame(commands);
        var texels = probe.ReadTexture(target, new TextureRegion(0, 0, 0, width, height));
        device.Release(target.Handle);

        texels.ShouldBeApproximately(Enumerable.Repeat(color, width * height).ToList(), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void BeginRendering_WhenADrawFollowsWithoutViewportOrScissor_ShouldCoverTheRenderArea(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var width = _faker.Random.Int(1, 64);
        var height = _faker.Random.Int(1, 64);
        var clear = new Vector4(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float());
        var fill = new Vector4(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float());
        var target = probe.CreateTexture(new TextureDesc(width, height, 1, Format.Rgba8Unorm, TextureUsage.RenderTarget | TextureUsage.CopySource));
        var pipeline = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(probe.CompileShader(_fillColorVertex), probe.CompileShader(_fillColorPixel), [Format.Rgba8Unorm], CullMode.None, BlendMode.Opaque),
            "Fill color");

        var commands = device.BeginFrame();
        commands.Barrier([], [], [target.TransitionTo(TextureState.RenderTarget)]);
        commands.BeginRendering(new RenderingDesc([new ColorAttachment(target.Handle, LoadOp.Clear, StoreOp.Store, clear)], new Rectangle(0, 0, width, height)));
        commands.SetPipeline(pipeline);
        commands.PushConstants(new FillColorConstants(fill));
        commands.Draw(3, 1, 0, 0);
        commands.EndRendering();
        device.EndFrame(commands);
        var texels = probe.ReadTexture(target, new TextureRegion(0, 0, 0, width, height));
        device.Release(target.Handle);

        texels.ShouldBeApproximately(Enumerable.Repeat(fill, width * height).ToList(), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }
}
