using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Graph;

public class PassBuilderTests
{
    private static readonly Action<PassContext> _noop = _ => { };

    private readonly Faker _faker = new();

    [Fact]
    public void WriteDepth_WhenReferenceNarrowsToMipAboveZero_ShouldThrowArgumentOutOfRange()
    {
        var graph = new RenderGraph();
        var mip = _faker.Random.Int(1, 4);

        var add = () => graph.AddPass(
            _faker.Random.AlphaNumeric(12),
            pass => pass.WriteDepth(pass.CreateTexture(_faker.Random.AlphaNumeric(12), GraphFakes.TextureDescs.Generate() with { MipLevels = mip + 1 }).SelectMip(mip), LoadOp.Clear),
            _noop);

        add.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ReadDepth_WhenReferenceNarrowsToALayer_ShouldAttachThatLayer()
    {
        var graph = new RenderGraph();
        var layer = _faker.Random.Int(1, 5);
        var depth = default(TextureRef);

        graph.AddPass(
            _faker.Random.AlphaNumeric(12),
            pass =>
            {
                depth = pass.CreateTexture(_faker.Random.AlphaNumeric(12), GraphFakes.CreateDepthArray(layer + 1));
                pass.ReadDepth(depth.SelectLayer(layer));
            },
            _noop);

        graph.Describe().Passes[0].Depth.Should().Be(new GraphDepthAttachment(depth.Index, layer, LoadOp.Load, 0, true));
    }

    [Fact]
    public void WriteColor_WhenReferenceNarrowsToALayer_ShouldAttachMipZeroOfThatLayer()
    {
        var graph = new RenderGraph();
        var layer = _faker.Random.Int(1, 5);
        var load = _faker.PickRandom<LoadOp>();
        var color = default(TextureRef);

        graph.AddPass(
            _faker.Random.AlphaNumeric(12),
            pass =>
            {
                color = pass.CreateTexture(_faker.Random.AlphaNumeric(12), GraphFakes.TextureDescs.Generate() with { ArrayLayers = layer + 1 });
                pass.WriteColor(color.SelectLayer(layer), load);
            },
            _noop);

        graph.Describe().Passes[0].Colors.Should().Equal(new GraphColorAttachment(color.Index, 0, layer, load, default));
    }
}
