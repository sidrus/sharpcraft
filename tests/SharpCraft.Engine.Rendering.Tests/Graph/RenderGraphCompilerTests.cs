using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Graph;

public class RenderGraphCompilerTests
{
    private static readonly Action<PassContext> _noop = _ => { };

    private readonly Faker _faker = new();

    [Fact]
    public void Compile_WhenPassReadsTextureNoEarlierPassWrites_ShouldThrowUnwrittenResource()
    {
        var graph = new RenderGraph();
        var passName = Name();
        var textureName = Name();
        var texture = default(TextureRef);
        graph.AddPass(Name(), pass => texture = pass.CreateTexture(textureName, GraphFakes.TextureDescs.Generate()), _noop);
        graph.AddPass(
            passName,
            pass =>
            {
                pass.ReadTexture(texture);
                pass.HasSideEffects();
            },
            _noop);

        var compile = () => RenderGraphCompiler.Compile(graph.Describe());

        var thrown = compile.Should().Throw<UnwrittenResourceException>().Which;
        thrown.Pass.Should().Be(passName);
        thrown.Resource.Should().Be(textureName);
    }

    [Fact]
    public void Compile_WhenPassReadsBufferNoEarlierPassWrites_ShouldThrowUnwrittenResource()
    {
        var graph = new RenderGraph();
        var passName = Name();
        var bufferName = Name();
        graph.AddPass(
            passName,
            pass =>
            {
                pass.ReadBuffer(pass.CreateBuffer(bufferName, GraphFakes.BufferDescs.Generate()), BarrierSync.VertexShading);
                pass.HasSideEffects();
            },
            _noop);

        var compile = () => RenderGraphCompiler.Compile(graph.Describe());

        var thrown = compile.Should().Throw<UnwrittenResourceException>().Which;
        thrown.Pass.Should().Be(passName);
        thrown.Resource.Should().Be(bufferName);
    }

    [Fact]
    public void Compile_WhenPassReadsImportedTextureNoPassWrites_ShouldKeepThePass()
    {
        var graph = new RenderGraph();
        var passName = Name();
        var imported = ImportShaderResource(graph);
        graph.AddPass(
            passName,
            pass =>
            {
                pass.ReadTexture(imported);
                pass.HasSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(passName);
    }

    [Fact]
    public void Compile_WhenNothingConsumesAPass_ShouldCullItAndItsProducers()
    {
        var graph = new RenderGraph();
        var keptName = Name();
        var first = default(TextureRef);
        graph.AddPass(
            Name(),
            pass =>
            {
                first = pass.CreateTexture(Name(), GraphFakes.TextureDescs.Generate());
                pass.WriteColor(first, LoadOp.Clear);
            },
            _noop);
        graph.AddPass(
            Name(),
            pass =>
            {
                pass.ReadTexture(first);
                pass.WriteColor(pass.CreateTexture(Name(), GraphFakes.TextureDescs.Generate()), LoadOp.Clear);
            },
            _noop);
        graph.AddPass(
            keptName,
            pass =>
            {
                pass.WriteColor(pass.CreateTexture(Name(), GraphFakes.TextureDescs.Generate()), LoadOp.Clear);
                pass.HasSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(keptName);
    }

    [Fact]
    public void Compile_WhenPassHasSideEffects_ShouldKeepItAndItsProducers()
    {
        var graph = new RenderGraph();
        var producerName = Name();
        var consumerName = Name();
        var texture = default(TextureRef);
        graph.AddPass(
            producerName,
            pass =>
            {
                texture = pass.CreateTexture(Name(), GraphFakes.TextureDescs.Generate());
                pass.WriteColor(texture, LoadOp.Clear);
            },
            _noop);
        graph.AddPass(
            consumerName,
            pass =>
            {
                pass.ReadTexture(texture);
                pass.HasSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(producerName, consumerName);
    }

    [Fact]
    public void Compile_WhenPassWritesImportedTexture_ShouldKeepIt()
    {
        var graph = new RenderGraph();
        var passName = Name();
        var imported = ImportShaderResource(graph);
        graph.AddPass(passName, pass => pass.WriteColor(imported, LoadOp.Clear), _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(passName);
    }

    [Fact]
    public void Compile_WhenWriteLoadsEarlierContents_ShouldKeepTheEarlierWriter()
    {
        var graph = new RenderGraph();
        var names = new[] { Name(), Name(), Name() };
        var texture = default(TextureRef);
        graph.AddPass(
            names[0],
            pass =>
            {
                texture = pass.CreateTexture(Name(), GraphFakes.TextureDescs.Generate());
                pass.WriteColor(texture, LoadOp.Clear);
            },
            _noop);
        graph.AddPass(names[1], pass => pass.WriteColor(texture, LoadOp.Load), _noop);
        graph.AddPass(
            names[2],
            pass =>
            {
                pass.ReadTexture(texture);
                pass.HasSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(names);
    }

    [Fact]
    public void Compile_WhenWriteClearsEarlierContents_ShouldCullTheEarlierWriter()
    {
        var graph = new RenderGraph();
        var clearName = Name();
        var readName = Name();
        var texture = default(TextureRef);
        graph.AddPass(
            Name(),
            pass =>
            {
                texture = pass.CreateTexture(Name(), GraphFakes.TextureDescs.Generate());
                pass.WriteColor(texture, LoadOp.Clear);
            },
            _noop);
        graph.AddPass(clearName, pass => pass.WriteColor(texture, _faker.PickRandom(LoadOp.Clear, LoadOp.DontCare)), _noop);
        graph.AddPass(
            readName,
            pass =>
            {
                pass.ReadTexture(texture);
                pass.HasSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(clearName, readName);
    }

    [Fact]
    public void Compile_WhenPassUsesOneMipTwice_ShouldThrowInvalidOperation()
    {
        var graph = new RenderGraph();
        var texture = default(TextureRef);
        graph.AddPass(
            Name(),
            pass =>
            {
                texture = pass.CreateTexture(Name(), GraphFakes.TextureDescs.Generate());
                pass.WriteColor(texture, LoadOp.Clear);
            },
            _noop);
        graph.AddPass(
            Name(),
            pass =>
            {
                pass.ReadTexture(texture);
                pass.WriteColor(texture, LoadOp.Load);
                pass.HasSideEffects();
            },
            _noop);

        var compile = () => RenderGraphCompiler.Compile(graph.Describe());

        compile.Should().Throw<InvalidOperationException>();
    }

    private TextureRef ImportShaderResource(RenderGraph graph)
    {
        var state = new TextureAccess(BarrierSync.PixelShading, BarrierAccess.ShaderResource, TextureLayout.ShaderResource);
        return graph.ImportTexture(Name(), new TextureHandle(_faker.Random.UInt(), _faker.Random.UInt(1)), GraphFakes.TextureDescs.Generate(), state, state);
    }

    private string Name() => _faker.Random.AlphaNumeric(12);
}
