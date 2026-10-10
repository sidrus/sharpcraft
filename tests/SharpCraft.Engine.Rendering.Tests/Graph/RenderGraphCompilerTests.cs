using System.Numerics;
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
        var passName = CreateName();
        var textureName = CreateName();
        var texture = default(TextureRef);
        graph.AddPass(CreateName(), pass => texture = pass.CreateTexture(textureName, GraphFakes.TextureDescs.Generate()), _noop);
        graph.AddPass(
            passName,
            pass =>
            {
                pass.ReadTexture(texture);
                pass.MarkSideEffects();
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
        var passName = CreateName();
        var bufferName = CreateName();
        graph.AddPass(
            passName,
            pass =>
            {
                pass.ReadBuffer(pass.CreateBuffer(bufferName, GraphFakes.BufferDescs.Generate()), BarrierSync.VertexShading);
                pass.MarkSideEffects();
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
        var passName = CreateName();
        var imported = ImportShaderResource(graph);
        graph.AddPass(
            passName,
            pass =>
            {
                pass.ReadTexture(imported);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(passName);
    }

    [Fact]
    public void Compile_WhenNothingConsumesAPass_ShouldCullItAndItsProducers()
    {
        var graph = new RenderGraph();
        var keptName = CreateName();
        var first = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                first = pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate());
                pass.WriteColor(first, LoadOp.Clear);
            },
            _noop);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.ReadTexture(first);
                pass.WriteColor(pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate()), LoadOp.Clear);
            },
            _noop);
        graph.AddPass(
            keptName,
            pass =>
            {
                pass.WriteColor(pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate()), LoadOp.Clear);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(keptName);
    }

    [Fact]
    public void Compile_WhenPassHasSideEffects_ShouldKeepItAndItsProducers()
    {
        var graph = new RenderGraph();
        var producerName = CreateName();
        var consumerName = CreateName();
        var texture = default(TextureRef);
        graph.AddPass(
            producerName,
            pass =>
            {
                texture = pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate());
                pass.WriteColor(texture, LoadOp.Clear);
            },
            _noop);
        graph.AddPass(
            consumerName,
            pass =>
            {
                pass.ReadTexture(texture);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(producerName, consumerName);
    }

    [Fact]
    public void Compile_WhenPassWritesImportedTexture_ShouldKeepIt()
    {
        var graph = new RenderGraph();
        var passName = CreateName();
        var imported = ImportShaderResource(graph);
        graph.AddPass(passName, pass => pass.WriteColor(imported, LoadOp.Clear), _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(passName);
    }

    [Fact]
    public void Compile_WhenWriteLoadsEarlierContents_ShouldKeepTheEarlierWriter()
    {
        var graph = new RenderGraph();
        var names = new[] { CreateName(), CreateName(), CreateName() };
        var texture = default(TextureRef);
        graph.AddPass(
            names[0],
            pass =>
            {
                texture = pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate());
                pass.WriteColor(texture, LoadOp.Clear);
            },
            _noop);
        graph.AddPass(names[1], pass => pass.WriteColor(texture, LoadOp.Load), _noop);
        graph.AddPass(
            names[2],
            pass =>
            {
                pass.ReadTexture(texture);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(names);
    }

    [Fact]
    public void Compile_WhenWriteClearsEarlierContents_ShouldCullTheEarlierWriter()
    {
        var graph = new RenderGraph();
        var clearName = CreateName();
        var readName = CreateName();
        var texture = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                texture = pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate());
                pass.WriteColor(texture, LoadOp.Clear);
            },
            _noop);
        graph.AddPass(clearName, pass => pass.WriteColor(texture, _faker.PickRandom(LoadOp.Clear, LoadOp.DontCare)), _noop);
        graph.AddPass(
            readName,
            pass =>
            {
                pass.ReadTexture(texture);
                pass.MarkSideEffects();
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
            CreateName(),
            pass =>
            {
                texture = pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate());
                pass.WriteColor(texture, LoadOp.Clear);
            },
            _noop);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.ReadTexture(texture);
                pass.WriteColor(texture, LoadOp.Load);
                pass.MarkSideEffects();
            },
            _noop);

        var compile = () => RenderGraphCompiler.Compile(graph.Describe());

        compile.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Compile_WhenGraphicsPassDeclaresAttachments_ShouldCarryLoadOpsAndClearValues()
    {
        var graph = new RenderGraph();
        var desc = GraphFakes.TextureDescs.Generate();
        var clearColor = new Vector4(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float());
        var clearDepth = _faker.Random.Float();
        var (cleared, loaded, depth) = (default(TextureRef), default(TextureRef), default(TextureRef));
        graph.AddPass(
            CreateName(),
            pass =>
            {
                cleared = pass.CreateTexture(CreateName(), desc);
                loaded = pass.CreateTexture(CreateName(), desc);
                depth = pass.CreateTexture(CreateName(), desc with { Format = Format.D32Float });
                pass.WriteColor(cleared, LoadOp.Clear, clearColor);
                pass.WriteColor(loaded, LoadOp.Load);
                pass.WriteDepth(depth, LoadOp.Clear, clearDepth);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[0].Attachments.Should().BeEquivalentTo(
            new PassAttachments(
                [new GraphColorAttachment(cleared.Index, 0, 0, LoadOp.Clear, clearColor), new GraphColorAttachment(loaded.Index, 0, 0, LoadOp.Load, Vector4.Zero)],
                new GraphDepthAttachment(depth.Index, 0, LoadOp.Clear, clearDepth, false),
                new Extent2D(desc.Width, desc.Height)));
    }

    [Fact]
    public void Compile_WhenPassOnlyTestsDepth_ShouldAttachReadOnlyDepth()
    {
        var graph = new RenderGraph();
        var desc = GraphFakes.TextureDescs.Generate() with { Format = Format.D32Float };
        var depth = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                depth = pass.CreateTexture(CreateName(), desc);
                pass.WriteDepth(depth, LoadOp.Clear);
            },
            _noop);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.ReadDepth(depth);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[1].Attachments.Should().BeEquivalentTo(
            new PassAttachments([], new GraphDepthAttachment(depth.Index, 0, LoadOp.Load, 0, true), new Extent2D(desc.Width, desc.Height)));
    }

    [Fact]
    public void Compile_WhenColorTargetsAMip_ShouldSizeAttachmentsToTheMip()
    {
        var graph = new RenderGraph();
        var mip = _faker.Random.Int(1, 4);
        var desc = GraphFakes.TextureDescs.Generate() with { MipLevels = mip + 1 };
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.WriteColor(pass.CreateTexture(CreateName(), desc).SelectMip(mip), LoadOp.DontCare);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[0].Attachments.Should().BeEquivalentTo(new { Size = new Extent2D(Math.Max(1, desc.Width >> mip), Math.Max(1, desc.Height >> mip)) });
    }

    [Fact]
    public void Compile_WhenTransientsAreUsed_ShouldReportFirstAndLastUseOfTheSurvivingPasses()
    {
        var graph = new RenderGraph();
        var (textureName, outputName, bufferName) = (CreateName(), CreateName(), CreateName());
        var (textureDesc, outputDesc, bufferDesc) = (GraphFakes.TextureDescs.Generate(), GraphFakes.TextureDescs.Generate(), GraphFakes.BufferDescs.Generate());
        var (texture, output, buffer) = (default(TextureRef), default(TextureRef), default(BufferRef));
        graph.AddPass(CreateName(), pass => pass.WriteColor(pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate()), LoadOp.Clear), _noop);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                texture = pass.CreateTexture(textureName, textureDesc);
                buffer = pass.CreateBuffer(bufferName, bufferDesc);
                pass.WriteColor(texture, LoadOp.Clear);
                pass.WriteBuffer(buffer);
            },
            _noop);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                output = pass.CreateTexture(outputName, outputDesc);
                pass.ReadTexture(texture);
                pass.WriteColor(output, LoadOp.Clear);
            },
            _noop);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.ReadTexture(output);
                pass.ReadBuffer(buffer, BarrierSync.PixelShading);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.TransientTextures.Should().BeEquivalentTo(
            [new TransientTexture(texture.Index, textureName, textureDesc, 0, 1), new TransientTexture(output.Index, outputName, outputDesc, 1, 2)],
            options => options.WithStrictOrdering());
        compiled.TransientBuffers.Should().BeEquivalentTo([new TransientBuffer(buffer.Index, bufferName, bufferDesc, 0, 2)]);
    }

    [Fact]
    public void Compile_WhenPassReadsALayerOnlyAnotherLayerWasWrittenIn_ShouldThrowUnwrittenResource()
    {
        var graph = new RenderGraph();
        var passName = CreateName();
        var textureName = CreateName();
        var shadow = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                shadow = pass.CreateTexture(textureName, GraphFakes.CreateDepthArray(2));
                pass.WriteDepth(shadow.SelectLayer(0), LoadOp.Clear);
            },
            _noop);
        graph.AddPass(
            passName,
            pass =>
            {
                pass.ReadTexture(shadow.SelectLayer(1));
                pass.MarkSideEffects();
            },
            _noop);

        var compile = () => RenderGraphCompiler.Compile(graph.Describe());

        var thrown = compile.Should().Throw<UnwrittenResourceException>().Which;
        thrown.Pass.Should().Be(passName);
        thrown.Resource.Should().Be(textureName);
    }

    [Fact]
    public void Compile_WhenAWholeReadCoversAnUnwrittenTransientLayer_ShouldThrowUnwrittenResource()
    {
        var graph = new RenderGraph();
        var passName = CreateName();
        var shadow = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                shadow = pass.CreateTexture(CreateName(), GraphFakes.CreateDepthArray(4));
                pass.WriteDepth(shadow.SelectLayer(2), LoadOp.Clear);
            },
            _noop);
        graph.AddPass(
            passName,
            pass =>
            {
                pass.ReadTexture(shadow);
                pass.MarkSideEffects();
            },
            _noop);

        var compile = () => RenderGraphCompiler.Compile(graph.Describe());

        compile.Should().Throw<UnwrittenResourceException>().Which.Pass.Should().Be(passName);
    }

    [Fact]
    public void Compile_WhenPassUsesOneLayerTwice_ShouldThrowInvalidOperation()
    {
        var graph = new RenderGraph();
        var layer = _faker.Random.Int(0, 3);
        var texture = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                texture = pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate() with { ArrayLayers = 4 });
                pass.ReadWriteStorage(texture);
            },
            _noop);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.ReadTexture(texture.SelectLayer(layer));
                pass.CopySource(texture.SelectLayer(layer));
                pass.MarkSideEffects();
            },
            _noop);

        var compile = () => RenderGraphCompiler.Compile(graph.Describe());

        compile.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Compile_WhenPassUsesTwoLayersOfOneTexture_ShouldKeepThePass()
    {
        var graph = new RenderGraph();
        var names = new[] { CreateName(), CreateName() };
        var texture = default(TextureRef);
        graph.AddPass(
            names[0],
            pass =>
            {
                texture = pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate() with { ArrayLayers = 2 });
                pass.ReadWriteStorage(texture);
            },
            _noop);
        graph.AddPass(
            names[1],
            pass =>
            {
                pass.ReadTexture(texture.SelectLayer(0));
                pass.CopySource(texture.SelectLayer(1));
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(names);
    }

    [Fact]
    public void Compile_WhenOnlyAnotherLayerIsRead_ShouldCullTheEarlierLayersWriter()
    {
        var graph = new RenderGraph();
        var names = new[] { CreateName(), CreateName() };
        var texture = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                texture = pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate() with { ArrayLayers = 2 });
                pass.ReadWriteStorage(texture.SelectLayer(0));
            },
            _noop);
        graph.AddPass(names[0], pass => pass.ReadWriteStorage(texture.SelectLayer(1)), _noop);
        graph.AddPass(
            names[1],
            pass =>
            {
                pass.ReadTexture(texture.SelectLayer(1));
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(names);
    }

    [Fact]
    public void Compile_WhenWriteDepthTargetsALayer_ShouldAttachThatLayer()
    {
        var graph = new RenderGraph();
        var layers = _faker.Random.Int(2, 6);
        var layer = _faker.Random.Int(1, layers - 1);
        var clearDepth = _faker.Random.Float();
        var desc = GraphFakes.CreateDepthArray(layers);
        var shadow = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                shadow = pass.CreateTexture(CreateName(), desc);
                pass.WriteDepth(shadow.SelectLayer(layer), LoadOp.Clear, clearDepth);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[0].Attachments.Should().BeEquivalentTo(
            new PassAttachments([], new GraphDepthAttachment(shadow.Index, layer, LoadOp.Clear, clearDepth, false), new Extent2D(desc.Width, desc.Height)));
    }

    private TextureRef ImportShaderResource(RenderGraph graph)
    {
        var state = new TextureAccess(BarrierSync.PixelShading, BarrierAccess.ShaderResource, TextureLayout.ShaderResource);
        return graph.ImportTexture(CreateName(), new TextureHandle(_faker.Random.UInt(), _faker.Random.UInt(1)), GraphFakes.TextureDescs.Generate(), state, state);
    }

    private string CreateName() => _faker.Random.AlphaNumeric(12);
}
