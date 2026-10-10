using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Graph;

public class RenderGraphCompilerImportTests
{
    private static readonly Action<PassContext> _noop = _ => { };
    private static readonly TextureAccess _present = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Present);
    private static readonly TextureAccess _sampled = new(BarrierSync.PixelShading, BarrierAccess.ShaderResource, TextureLayout.ShaderResource);
    private static readonly TextureAccess _rendered = new(BarrierSync.RenderTarget, BarrierAccess.RenderTarget, TextureLayout.RenderTarget);

    private readonly Faker _faker = new();

    [Fact]
    public void Compile_WhenImportHasAFinalState_ShouldEndInIt()
    {
        var graph = new RenderGraph();
        var backBuffer = graph.ImportTexture(CreateName(), CreateRandomTexture(), GraphFakes.TextureDescs.Generate(), _present, _present);
        graph.AddPass(CreateName(), pass => pass.WriteColor(backBuffer, LoadOp.DontCare), _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.FinalBarriers.Textures.Should().Equal(
            new GraphTextureBarrier(
                backBuffer.Index,
                BarrierSync.RenderTarget,
                BarrierSync.None,
                BarrierAccess.RenderTarget,
                BarrierAccess.NoAccess,
                TextureLayout.RenderTarget,
                TextureLayout.Present,
                new SubresourceRange(0, 1),
                false));
    }

    [Fact]
    public void Compile_WhenHistoryEndStateSeedsTheNextCompile_ShouldEmitNoRedundantBarrier()
    {
        var name = CreateName();
        var handle = CreateRandomTexture();
        var desc = GraphFakes.TextureDescs.Generate();
        var first = new RenderGraph();
        var history = first.ImportTexture(name, handle, desc, _sampled, null);
        first.AddPass(CreateName(), pass => pass.WriteColor(history, LoadOp.Clear), _noop);
        AddComputeReadPass(first, history);
        var firstCompiled = RenderGraphCompiler.Compile(first.Describe());
        var second = new RenderGraph();
        second.ImportTexture(name, handle, desc, firstCompiled.TextureEndStates[0].State, null);
        AddComputeReadPass(second, history);

        var secondCompiled = RenderGraphCompiler.Compile(second.Describe());

        firstCompiled.TextureEndStates.Should().Equal(
            new TextureEndState(history.Index, new TextureAccess(BarrierSync.ComputeShading, BarrierAccess.ShaderResource, TextureLayout.ShaderResource)));
        secondCompiled.Passes[0].Barriers.Textures.Should().BeEmpty();
    }

    [Fact]
    public void Compile_WhenHistoryMipsEndInDifferentStates_ShouldBringThemToTheLastUse()
    {
        var graph = new RenderGraph();
        var history = graph.ImportTexture(CreateName(), CreateRandomTexture(), GraphFakes.TextureDescs.Generate() with { MipLevels = 2 }, _sampled, null);
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.ReadTexture(history.SelectMip(0));
                pass.WriteColor(history.SelectMip(1), LoadOp.DontCare);
            },
            _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.FinalBarriers.Textures.Should().Equal(
            new GraphTextureBarrier(
                history.Index,
                BarrierSync.PixelShading,
                BarrierSync.RenderTarget,
                BarrierAccess.ShaderResource,
                BarrierAccess.RenderTarget,
                TextureLayout.ShaderResource,
                TextureLayout.RenderTarget,
                new SubresourceRange(0, 1),
                false));
        compiled.TextureEndStates.Should().Equal(new TextureEndState(history.Index, _rendered));
    }

    [Fact]
    public void Compile_WhenImportedBufferHasAFinalState_ShouldEndInIt()
    {
        var graph = new RenderGraph();
        var vertexRead = new BufferAccess(BarrierSync.VertexShading, BarrierAccess.ShaderResource);
        var buffer = graph.ImportBuffer(CreateName(), CreateRandomBuffer(), GraphFakes.BufferDescs.Generate(), vertexRead, vertexRead);
        graph.AddPass(CreateName(), pass => pass.WriteBuffer(buffer), _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.FinalBarriers.Buffers.Should().Equal(
            new GraphBufferBarrier(buffer.Index, BarrierSync.ComputeShading, BarrierSync.VertexShading, BarrierAccess.UnorderedAccess, BarrierAccess.ShaderResource));
    }

    [Fact]
    public void Compile_WhenImportedBufferHasNoFinalState_ShouldReportItsLastUse()
    {
        var graph = new RenderGraph();
        var buffer = graph.ImportBuffer(
            CreateName(),
            CreateRandomBuffer(),
            GraphFakes.BufferDescs.Generate(),
            new BufferAccess(BarrierSync.VertexShading, BarrierAccess.ShaderResource),
            null);
        graph.AddPass(CreateName(), pass => pass.WriteBuffer(buffer), _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.BufferEndStates.Should().Equal(new BufferEndState(buffer.Index, new BufferAccess(BarrierSync.ComputeShading, BarrierAccess.UnorderedAccess)));
    }

    [Fact]
    public void Compile_WhenAnArrayImportIsSampled_ShouldMoveEveryLayerFromTheInitialState()
    {
        var graph = new RenderGraph();
        var layers = _faker.Random.Int(2, 6);
        var imported = graph.ImportTexture(CreateName(), CreateRandomTexture(), GraphFakes.TextureDescs.Generate() with { ArrayLayers = layers }, _rendered, null);
        AddComputeReadPass(graph, imported);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes[0].Barriers.Textures.Should().Equal(
            new GraphTextureBarrier(
                imported.Index,
                BarrierSync.RenderTarget,
                BarrierSync.ComputeShading,
                BarrierAccess.RenderTarget,
                BarrierAccess.ShaderResource,
                TextureLayout.RenderTarget,
                TextureLayout.ShaderResource,
                new SubresourceRange(0, 1, 0, layers),
                false));
    }

    [Fact]
    public void Compile_WhenPassesWriteDifferentLayersOfAnImport_ShouldKeepEachThroughItsOwnRoot()
    {
        var graph = new RenderGraph();
        var names = new[] { CreateName(), CreateName() };
        var imported = graph.ImportTexture(CreateName(), CreateRandomTexture(), GraphFakes.TextureDescs.Generate() with { ArrayLayers = 4 }, _sampled, null);
        graph.AddPass(names[0], pass => pass.ReadWriteStorage(imported.SelectLayer(0)), _noop);
        graph.AddPass(names[1], pass => pass.ReadWriteStorage(imported.SelectLayer(3)), _noop);

        var compiled = RenderGraphCompiler.Compile(graph.Describe());

        compiled.Passes.Select(pass => pass.Name).Should().Equal(names);
        compiled.Passes[1].Barriers.Textures.Should().Equal(
            new GraphTextureBarrier(
                imported.Index,
                BarrierSync.PixelShading,
                BarrierSync.ComputeShading,
                BarrierAccess.ShaderResource,
                BarrierAccess.UnorderedAccess,
                TextureLayout.ShaderResource,
                TextureLayout.UnorderedAccess,
                new SubresourceRange(0, 1, 3, 1),
                false));
    }

    private void AddComputeReadPass(RenderGraph graph, TextureRef texture)
    {
        graph.AddPass(
            CreateName(),
            pass =>
            {
                pass.ReadTexture(texture, BarrierSync.ComputeShading);
                pass.MarkSideEffects();
            },
            _noop);
    }

    private TextureHandle CreateRandomTexture() => new(_faker.Random.UInt(), _faker.Random.UInt(1));

    private BufferHandle CreateRandomBuffer() => new(_faker.Random.UInt(), _faker.Random.UInt(1));

    private string CreateName() => _faker.Random.AlphaNumeric(12);
}
