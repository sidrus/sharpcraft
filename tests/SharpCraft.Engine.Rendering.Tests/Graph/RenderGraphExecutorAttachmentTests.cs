using AwesomeAssertions;
using Bogus;
using NSubstitute;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Graph;

public class RenderGraphExecutorAttachmentTests
{
    private static readonly TextureAccess _rendered = new(BarrierSync.RenderTarget, BarrierAccess.RenderTarget, TextureLayout.RenderTarget);
    private static readonly TextureAccess _depthWritten = new(BarrierSync.DepthStencil, BarrierAccess.DepthStencilWrite, TextureLayout.DepthStencilWrite);

    private readonly Faker _faker = new();

    [Fact]
    public void Execute_WhenAColorAttachmentIsNotMipZero_ShouldThrowNotSupportedException()
    {
        var mip = _faker.Random.Int(1, 4);
        var graph = new RenderGraph();
        var target = graph.ImportTexture(
            _faker.Lorem.Word(),
            new TextureHandle(_faker.Random.UInt(1), 1),
            GraphFakes.TextureDescs.Generate() with { MipLevels = mip + 1 },
            _rendered,
            null);
        graph.AddPass(_faker.Lorem.Word(), pass => pass.WriteColor(target.SelectMip(mip), LoadOp.Clear), _ => { });
        using var executor = new RenderGraphExecutor(Substitute.For<IGpuDevice>());

        var execute = () => executor.Execute(graph, new RecordingCommandList());

        execute.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void Execute_WhenAPassReadsDepth_ShouldBeginRenderingWithAReadOnlyDepthAttachment()
    {
        var colorDesc = GraphFakes.TextureDescs.Generate();
        var depthHandle = new TextureHandle(_faker.Random.UInt(1), 1);
        var graph = new RenderGraph();
        var color = graph.ImportTexture(_faker.Lorem.Word(), new TextureHandle(_faker.Random.UInt(1), 1), colorDesc, _rendered, null);
        var depth = graph.ImportTexture(
            _faker.Lorem.Word(),
            depthHandle,
            colorDesc with { Format = Format.D32Float, Usage = TextureUsage.DepthStencil },
            _depthWritten,
            null);
        graph.AddPass(
            _faker.Lorem.Word(),
            pass =>
            {
                pass.WriteColor(color, LoadOp.Load);
                pass.ReadDepth(depth);
            },
            _ => { });
        var device = Substitute.For<IGpuDevice>();
        device.CompletedTimestamps.Returns(new GpuTimestamps(0, new ulong[TimestampQueries.Capacity]));
        var commands = new RecordingCommandList();
        using var executor = new RenderGraphExecutor(device);

        executor.Execute(graph, commands);

        commands.Renderings.Should().ContainSingle()
            .Which.Depth.Should().Be(new DepthAttachment(depthHandle, LoadOp.Load, StoreOp.Store, 0, true));
    }
}
