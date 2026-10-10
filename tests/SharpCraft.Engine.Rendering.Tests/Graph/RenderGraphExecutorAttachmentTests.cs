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
    public void Execute_WhenAColorAttachmentIsNotLayerZero_ShouldThrowNotSupportedException()
    {
        var layer = _faker.Random.Int(1, 4);
        var graph = new RenderGraph();
        var target = graph.ImportTexture(
            _faker.Lorem.Word(),
            new TextureHandle(_faker.Random.UInt(1), 1),
            GraphFakes.TextureDescs.Generate() with { ArrayLayers = layer + 1 },
            _rendered,
            null);
        graph.AddPass(_faker.Lorem.Word(), pass => pass.WriteColor(target.SelectLayer(layer), LoadOp.Clear), _ => { });
        using var executor = new RenderGraphExecutor(Substitute.For<IGpuDevice>());

        var execute = () => executor.Execute(graph, new RecordingCommandList());

        execute.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void Execute_WhenAPassWritesOneDepthLayer_ShouldBeginRenderingOnThatLayer()
    {
        var layer = _faker.Random.Int(1, 5);
        var clearDepth = _faker.Random.Float();
        var depthHandle = new TextureHandle(_faker.Random.UInt(1), 1);
        var graph = new RenderGraph();
        var depth = graph.ImportTexture(_faker.Lorem.Word(), depthHandle, GraphFakes.CreateDepthArray(layer + 1), _depthWritten, null);
        graph.AddPass(_faker.Lorem.Word(), pass => pass.WriteDepth(depth.SelectLayer(layer), LoadOp.Clear, clearDepth), _ => { });
        var commands = new RecordingCommandList();
        using var executor = new RenderGraphExecutor(CreateDevice());

        executor.Execute(graph, commands);

        commands.Renderings.Should().ContainSingle()
            .Which.Depth.Should().Be(new DepthAttachment(depthHandle, LoadOp.Clear, StoreOp.Store, clearDepth, false, layer));
    }

    [Theory]
    [InlineData(TextureDimension.Texture2D, 1, TextureViewDimension.Texture2D)]
    [InlineData(TextureDimension.Texture2D, 4, TextureViewDimension.Texture2DArray)]
    [InlineData(TextureDimension.Cube, 6, TextureViewDimension.Cube)]
    public void Execute_WhenAPassSamplesATexture_ShouldViewEveryLayerInTheTexturesDimension(TextureDimension dimension, int layers, TextureViewDimension expected)
    {
        var handle = new TextureHandle(_faker.Random.UInt(1), 1);
        var desc = GraphFakes.TextureDescs.Generate() with { MipLevels = _faker.Random.Int(1, 5), Dimension = dimension, ArrayLayers = layers };
        var graph = new RenderGraph();
        var sampled = graph.ImportTexture(_faker.Lorem.Word(), handle, desc, _rendered, null);
        graph.AddPass(
            _faker.Lorem.Word(),
            pass =>
            {
                pass.ReadTexture(sampled);
                pass.MarkSideEffects();
            },
            _ => { });
        var device = CreateDevice();
        using var executor = new RenderGraphExecutor(device);

        executor.Execute(graph, new RecordingCommandList());

        device.Received(1).CreateShaderResourceView(handle, new TextureViewDesc(desc.Format, 0, desc.MipLevels, expected, 0, layers));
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
        var commands = new RecordingCommandList();
        using var executor = new RenderGraphExecutor(CreateDevice());

        executor.Execute(graph, commands);

        commands.Renderings.Should().ContainSingle()
            .Which.Depth.Should().Be(new DepthAttachment(depthHandle, LoadOp.Load, StoreOp.Store, 0, true));
    }

    private static IGpuDevice CreateDevice()
    {
        var device = Substitute.For<IGpuDevice>();
        device.CompletedTimestamps.Returns(new GpuTimestamps(0, new ulong[TimestampQueries.Capacity]));
        return device;
    }
}
