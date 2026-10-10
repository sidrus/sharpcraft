using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Graph;

public class GraphResourceTableTests
{
    private static readonly Action<PassContext> _noop = _ => { };

    private readonly Faker _faker = new();

    [Fact]
    public void Bindless_WhenTextureWasSetWithoutAView_ShouldThrowInvalidOperation()
    {
        var (description, texture) = DescribeOneTexture();
        var table = new GraphResourceTable(description);
        table.SetTexture(texture.Index, new TextureHandle(_faker.Random.UInt(), _faker.Random.UInt(1)), null);

        var bindless = () => table.ResolveBindless(texture);

        bindless.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Texture_WhenTextureWasNeverSet_ShouldThrowInvalidOperation()
    {
        var (description, texture) = DescribeOneTexture();
        var table = new GraphResourceTable(description);

        var resolve = () => table.ResolveTexture(texture);

        resolve.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Buffer_WhenBufferWasNeverSet_ShouldThrowInvalidOperation()
    {
        var graph = new RenderGraph();
        var buffer = default(BufferRef);
        graph.AddPass(_faker.Random.AlphaNumeric(12), pass => buffer = pass.CreateBuffer(_faker.Random.AlphaNumeric(12), GraphFakes.BufferDescs.Generate()), _noop);
        var table = new GraphResourceTable(graph.Describe());

        var resolve = () => table.ResolveBuffer(buffer);

        resolve.Should().Throw<InvalidOperationException>();
    }

    private (GraphDescription Description, TextureRef Texture) DescribeOneTexture()
    {
        var graph = new RenderGraph();
        var texture = default(TextureRef);
        graph.AddPass(_faker.Random.AlphaNumeric(12), pass => texture = pass.CreateTexture(_faker.Random.AlphaNumeric(12), GraphFakes.TextureDescs.Generate()), _noop);
        return (graph.Describe(), texture);
    }
}
