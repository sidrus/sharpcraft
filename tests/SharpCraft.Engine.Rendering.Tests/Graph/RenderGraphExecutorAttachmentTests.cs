using AwesomeAssertions;
using Bogus;
using NSubstitute;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Graph;

public class RenderGraphExecutorAttachmentTests
{
    private static readonly TextureAccess _rendered = new(BarrierSync.RenderTarget, BarrierAccess.RenderTarget, TextureLayout.RenderTarget);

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
        graph.AddPass(_faker.Lorem.Word(), pass => pass.WriteColor(target.Mip(mip), LoadOp.Clear), _ => { });
        using var executor = new RenderGraphExecutor(Substitute.For<IGpuDevice>());

        var execute = () => executor.Execute(graph, new NullCommandList());

        execute.Should().Throw<NotSupportedException>();
    }
}
