using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Graph;

public class RenderGraphCompilerBarrierTests
{
    private static readonly Action<PassContext> _noop = _ => { };

    private readonly Faker _faker = new();

    [Fact]
    public void Compile_WhenRenderTargetIsSampledLater_ShouldEmitOneTransition()
    {
        var graph = new RenderGraph();
        var texture = AddClearPass(graph, 1);
        AddReadPass(graph, texture, BarrierSync.PixelShading);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[1].Barriers.Textures.Should().Equal(
            new GraphTextureBarrier(
                texture.Index,
                BarrierSync.RenderTarget,
                BarrierSync.PixelShading,
                BarrierAccess.RenderTarget,
                BarrierAccess.ShaderResource,
                TextureLayout.RenderTarget,
                TextureLayout.ShaderResource,
                new SubresourceRange(0, 1),
                false));
    }

    [Fact]
    public void Compile_WhenTwoPassesSampleInTheSameStage_ShouldEmitNothingBetweenThem()
    {
        var graph = new RenderGraph();
        var stage = _faker.PickRandom(BarrierSync.VertexShading, BarrierSync.PixelShading, BarrierSync.ComputeShading);
        var texture = AddClearPass(graph, 1);
        AddReadPass(graph, texture, stage);
        AddReadPass(graph, texture, stage);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[2].Barriers.Textures.Should().BeEmpty();
    }

    [Fact]
    public void Compile_WhenLaterReadIsInAStageTheFirstBarrierMissed_ShouldEmitABarrierFromTheLayoutTransition()
    {
        var graph = new RenderGraph();
        var texture = AddClearPass(graph, 1);
        AddReadPass(graph, texture, BarrierSync.PixelShading);
        AddReadPass(graph, texture, BarrierSync.ComputeShading);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[2].Barriers.Textures.Should().Equal(
            new GraphTextureBarrier(
                texture.Index,
                BarrierSync.PixelShading,
                BarrierSync.ComputeShading,
                BarrierAccess.ShaderResource,
                BarrierAccess.ShaderResource,
                TextureLayout.ShaderResource,
                TextureLayout.ShaderResource,
                new SubresourceRange(0, 1),
                false));
    }

    [Fact]
    public void Compile_WhenWriteFollowsReads_ShouldWaitOnTheReadStages()
    {
        var graph = new RenderGraph();
        var texture = AddClearPass(graph, 1);
        AddReadPass(graph, texture, BarrierSync.PixelShading);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.WriteColor(texture, LoadOp.Load);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[2].Barriers.Textures.Should().Equal(
            new GraphTextureBarrier(
                texture.Index,
                BarrierSync.PixelShading,
                BarrierSync.RenderTarget,
                BarrierAccess.ShaderResource,
                BarrierAccess.RenderTarget,
                TextureLayout.ShaderResource,
                TextureLayout.RenderTarget,
                new SubresourceRange(0, 1),
                false));
    }

    [Fact]
    public void Compile_WhenStorageWriteFollowsStorageWrite_ShouldEmitAnAccessBarrier()
    {
        var graph = new RenderGraph();
        var texture = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                texture = pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate());
                pass.ReadWriteStorage(texture);
            },
            _noop);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.ReadWriteStorage(texture);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[1].Barriers.Textures.Should().Equal(
            new GraphTextureBarrier(
                texture.Index,
                BarrierSync.ComputeShading,
                BarrierSync.ComputeShading,
                BarrierAccess.UnorderedAccess,
                BarrierAccess.UnorderedAccess,
                TextureLayout.UnorderedAccess,
                TextureLayout.UnorderedAccess,
                new SubresourceRange(0, 1),
                false));
    }

    [Fact]
    public void Compile_WhenDownsamplingMipByMip_ShouldTransitionEachMipSeparately()
    {
        var graph = new RenderGraph();
        var texture = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                texture = pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate() with { MipLevels = 3 });
                pass.WriteColor(texture.SelectMip(0), LoadOp.Clear);
            },
            _noop);
        AddDownsamplePass(graph, texture, 1);
        AddDownsamplePass(graph, texture, 2);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Skip(1).Select(pass => pass.Barriers.Textures).Should().BeEquivalentTo(
            new[]
            {
                new[] { CreateSampledAfterRenderBarrier(texture.Index, 0), CreateRenderedFromUndefinedBarrier(texture.Index, 1) },
                new[] { CreateSampledAfterRenderBarrier(texture.Index, 1), CreateRenderedFromUndefinedBarrier(texture.Index, 2) }
            },
            options => options.WithStrictOrdering());
    }

    [Fact]
    public void Compile_WhenTransientIsFirstUsed_ShouldDiscardFromUndefined()
    {
        var graph = new RenderGraph();
        var texture = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                texture = pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate() with { MipLevels = _faker.Random.Int(1, 5) });
                pass.WriteColor(texture, LoadOp.DontCare);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[0].Barriers.Textures.Should().Equal(CreateRenderedFromUndefinedBarrier(texture.Index, 0));
    }

    [Fact]
    public void Compile_WhenEveryMipMakesTheSameTransition_ShouldEmitOneBarrierOverTheRange()
    {
        var graph = new RenderGraph();
        var mips = _faker.Random.Int(2, 6);
        var texture = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                texture = pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate() with { MipLevels = mips });
                pass.ReadWriteStorage(texture);
            },
            _noop);
        AddReadPass(graph, texture, BarrierSync.PixelShading);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[1].Barriers.Textures.Should().Equal(
            new GraphTextureBarrier(
                texture.Index,
                BarrierSync.ComputeShading,
                BarrierSync.PixelShading,
                BarrierAccess.UnorderedAccess,
                BarrierAccess.ShaderResource,
                TextureLayout.UnorderedAccess,
                TextureLayout.ShaderResource,
                new SubresourceRange(0, mips),
                false));
    }

    [Fact]
    public void Compile_WhenBufferWriteIsReadLater_ShouldEmitOneBufferBarrier()
    {
        var graph = new RenderGraph();
        var buffer = default(BufferRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                buffer = pass.CreateBuffer(CreateName(), GraphFakes.BufferDescs.Generate());
                pass.WriteBuffer(buffer);
            },
            _noop);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.ReadBuffer(buffer, BarrierSync.VertexShading);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Barriers.Buffers).Should().BeEquivalentTo(
            new[]
            {
                Array.Empty<GraphBufferBarrier>(),
                [new GraphBufferBarrier(buffer.Index, BarrierSync.ComputeShading, BarrierSync.VertexShading, BarrierAccess.UnorderedAccess, BarrierAccess.ShaderResource)]
            },
            options => options.WithStrictOrdering());
    }

    [Fact]
    public void Compile_WhenOneLayerOfAnUndefinedImportIsDepthWrittenBeforeAWholeRead_ShouldDiscardOnlyTheUnwrittenLayers()
    {
        var graph = new RenderGraph();
        var undefined = new TextureAccess(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
        var shadow = graph.ImportTexture(CreateName(), new TextureHandle(_faker.Random.UInt(), _faker.Random.UInt(1)), GraphFakes.CreateDepthArray(4), undefined, null);
        graph.AddPass(CreateName(), pass => pass.WriteDepth(shadow.SelectLayer(2), LoadOp.Clear), _noop);
        AddReadPass(graph, shadow, BarrierSync.PixelShading);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[1].Barriers.Textures.Should().Equal(
            CreateSampledFromUndefinedBarrier(shadow.Index, new SubresourceRange(0, 1, 0, 2)),
            new GraphTextureBarrier(
                shadow.Index,
                BarrierSync.DepthStencil,
                BarrierSync.PixelShading,
                BarrierAccess.DepthStencilWrite,
                BarrierAccess.ShaderResource,
                TextureLayout.DepthStencilWrite,
                TextureLayout.ShaderResource,
                new SubresourceRange(0, 1, 2, 1),
                false),
            CreateSampledFromUndefinedBarrier(shadow.Index, new SubresourceRange(0, 1, 3, 1)));
    }

    [Fact]
    public void Compile_WhenSeparatePassesWriteLayersZeroAndOne_ShouldMergeTheSampledReadIntoOneBarrier()
    {
        var graph = new RenderGraph();
        var shadow = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                shadow = pass.CreateTexture(CreateName(), GraphFakes.CreateDepthArray(2));
                pass.WriteDepth(shadow.SelectLayer(0), LoadOp.Clear);
            },
            _noop);
        graph.AddPass(CreateName(), pass => pass.WriteDepth(shadow.SelectLayer(1), LoadOp.Clear), _noop);
        AddReadPass(graph, shadow, BarrierSync.PixelShading);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[2].Barriers.Textures.Should().Equal(
            new GraphTextureBarrier(
                shadow.Index,
                BarrierSync.DepthStencil,
                BarrierSync.PixelShading,
                BarrierAccess.DepthStencilWrite,
                BarrierAccess.ShaderResource,
                TextureLayout.DepthStencilWrite,
                TextureLayout.ShaderResource,
                new SubresourceRange(0, 1, 0, 2),
                false));
    }

    [Fact]
    public void Compile_WhenAPassReadsOneLayerAndWritesAnother_ShouldTransitionEachLayerSeparately()
    {
        var graph = new RenderGraph();
        var shadow = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                shadow = pass.CreateTexture(CreateName(), GraphFakes.CreateDepthArray(2));
                pass.WriteDepth(shadow.SelectLayer(0), LoadOp.Clear);
            },
            _noop);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.ReadTexture(shadow.SelectLayer(0));
                pass.WriteDepth(shadow.SelectLayer(1), LoadOp.Clear);
                pass.MarkSideEffects();
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[1].Barriers.Textures.Should().Equal(
            new GraphTextureBarrier(
                shadow.Index,
                BarrierSync.DepthStencil,
                BarrierSync.PixelShading,
                BarrierAccess.DepthStencilWrite,
                BarrierAccess.ShaderResource,
                TextureLayout.DepthStencilWrite,
                TextureLayout.ShaderResource,
                new SubresourceRange(0, 1, 0, 1),
                false),
            new GraphTextureBarrier(
                shadow.Index,
                BarrierSync.None,
                BarrierSync.DepthStencil,
                BarrierAccess.NoAccess,
                BarrierAccess.DepthStencilWrite,
                TextureLayout.Undefined,
                TextureLayout.DepthStencilWrite,
                new SubresourceRange(0, 1, 1, 1),
                true));
    }

    private static GraphTextureBarrier CreateSampledFromUndefinedBarrier(int texture, SubresourceRange range) => new(
        texture,
        BarrierSync.None,
        BarrierSync.PixelShading,
        BarrierAccess.NoAccess,
        BarrierAccess.ShaderResource,
        TextureLayout.Undefined,
        TextureLayout.ShaderResource,
        range,
        true);

    private static GraphTextureBarrier CreateSampledAfterRenderBarrier(int texture, int mip) => new(
        texture,
        BarrierSync.RenderTarget,
        BarrierSync.PixelShading,
        BarrierAccess.RenderTarget,
        BarrierAccess.ShaderResource,
        TextureLayout.RenderTarget,
        TextureLayout.ShaderResource,
        new SubresourceRange(mip, 1),
        false);

    private static GraphTextureBarrier CreateRenderedFromUndefinedBarrier(int texture, int mip) => new(
        texture,
        BarrierSync.None,
        BarrierSync.RenderTarget,
        BarrierAccess.NoAccess,
        BarrierAccess.RenderTarget,
        TextureLayout.Undefined,
        TextureLayout.RenderTarget,
        new SubresourceRange(mip, 1),
        true);

    private TextureRef AddClearPass(RenderGraph graph, int mips)
    {
        var texture = default(TextureRef);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                texture = pass.CreateTexture(CreateName(), GraphFakes.TextureDescs.Generate() with { MipLevels = mips });
                pass.WriteColor(texture, LoadOp.Clear);
            },
            _noop);
        return texture;
    }

    private void AddReadPass(RenderGraph graph, TextureRef texture, BarrierSync stage)
    {
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.ReadTexture(texture, stage);
                pass.MarkSideEffects();
            },
            _noop);
    }

    private void AddDownsamplePass(RenderGraph graph, TextureRef texture, int mip)
    {
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.ReadTexture(texture.SelectMip(mip - 1));
                pass.WriteColor(texture.SelectMip(mip), LoadOp.DontCare);
                pass.MarkSideEffects();
            },
            _noop);
    }

    private string CreateName() => _faker.Random.AlphaNumeric(12);
}
