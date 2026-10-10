using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class PipelineReleaseTests(GpuDeviceFixture fixture)
{
    private const float Tolerance = 1f / 255f;

    private static readonly ShaderManifestEntry _fillColorVertex = new("fill_color_vs", "FillColor.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _fillColorPixel = new("fill_color_ps", "FillColor.hlsl", "PSMain", ShaderStage.Pixel, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Release_WhenThePipelinesFrameIsRecording_ShouldKeepDrawingInThatFrame(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var width = _faker.Random.Int(1, 64);
        var height = _faker.Random.Int(1, 64);
        var fill = new Vector4(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float());
        var target = probe.CreateTexture(new TextureDesc(width, height, 1, Format.Rgba8Unorm, TextureUsage.RenderTarget | TextureUsage.CopySource));
        var pipeline = CreatePipeline(probe);

        var commands = device.BeginFrame();
        commands.Barrier([], [], [target.TransitionTo(TextureState.RenderTarget)]);
        commands.BeginRendering(new RenderingDesc([new ColorAttachment(target.Handle, LoadOp.Clear, StoreOp.Store, Vector4.Zero)], new Rectangle(0, 0, width, height)));
        commands.SetPipeline(pipeline);
        device.Release(pipeline);
        commands.PushConstants(new FillColorConstants(fill));
        commands.Draw(3, 1, 0, 0);
        commands.EndRendering();
        device.EndFrame(commands);
        var texels = probe.ReadTexture(target, new TextureRegion(0, 0, 0, width, height));
        device.Release(target.Handle);

        texels.ShouldBeApproximately(Enumerable.Repeat(fill, width * height).ToList(), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SetPipeline_WhenTheReleasedPipelinesFenceHasPassed_ShouldThrowStaleHandleException(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var pipeline = CreatePipeline(new GpuProbe(device));

        var commands = device.BeginFrame();
        device.Release(pipeline);
        device.EndFrame(commands);
        device.WaitIdle();
        commands = device.BeginFrame();
        var setPipeline = () => commands.SetPipeline(pipeline);
        var thrown = setPipeline.Should().Throw<StaleHandleException>().Which;
        device.EndFrame(commands);

        thrown.Index.Should().Be(pipeline.Index);
        thrown.Generation.Should().Be(pipeline.Generation);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static PipelineHandle CreatePipeline(GpuProbe probe) => probe.Device.CreateGraphicsPipeline(
        new GraphicsPipelineDesc(probe.CompileShader(_fillColorVertex), probe.CompileShader(_fillColorPixel), [Format.Rgba8Unorm], CullMode.None, BlendMode.Opaque),
        "Released fill color");
}
