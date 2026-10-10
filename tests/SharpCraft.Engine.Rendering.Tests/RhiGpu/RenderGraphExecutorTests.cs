using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class RenderGraphExecutorTests(GpuDeviceFixture fixture)
{
    private const float Tolerance = 1e-3f;
    private const float DepthTolerance = 1e-6f;

    private static readonly ShaderManifestEntry _vertex = new("graph_probe_vs", "GraphProbe.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _fill = new("graph_probe_fill_ps", "GraphProbe.hlsl", "PSFill", ShaderStage.Pixel, []);
    private static readonly ShaderManifestEntry _sample = new("graph_probe_sample_ps", "GraphProbe.hlsl", "PSSample", ShaderStage.Pixel, []);
    private static readonly ShaderManifestEntry _layerVertex = new("graph_layer_probe_vs", "GraphLayerProbe.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _layerDepth = new("graph_layer_probe_depth_ps", "GraphLayerProbe.hlsl", "PSDepth", ShaderStage.Pixel, []);
    private static readonly ShaderManifestEntry _sampleLayers = new("graph_layer_probe_sample_ps", "GraphLayerProbe.hlsl", "PSSampleLayers", ShaderStage.Pixel, []);
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);
    private static readonly TextureAccess _rendered = new(BarrierSync.RenderTarget, BarrierAccess.RenderTarget, TextureLayout.RenderTarget);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Execute_WhenAPassSamplesATransientAnEarlierPassCleared_ShouldDrawTheClearColor(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var color = CreateRandomColor();
        var target = CreateTarget(probe);
        var sample = CreatePipeline(probe, _sample, null);
        using var executor = new RenderGraphExecutor(device);

        ExecuteFrame(device, executor, BuildClearAndSampleGraph(target, color, sample, _ => { }));
        var texels = ReadGraphOutput(probe, target);
        device.Release(sample);
        device.Release(target.Handle);

        texels.ShouldBeApproximately(Repeat(color, target), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Execute_WhenAPassIsCulled_ShouldRunOnlyTheSurvivingPassOncePerExecution(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var target = CreateTarget(probe);
        var frames = _faker.Random.Int(1, 4);
        var culledRuns = 0;
        var survivingRuns = 0;
        using var executor = new RenderGraphExecutor(device);

        for (var frame = 0; frame < frames; frame++)
        {
            var graph = new RenderGraph();
            graph.AddPass(
                "Culled",
                pass => pass.WriteColor(pass.CreateTexture("Unread", target.Desc), LoadOp.Clear),
                _ => culledRuns++);
            var output = graph.ImportTexture("Target", target.Handle, target.Desc, _undefined, _copySource);
            graph.AddPass("Surviving", pass => pass.WriteColor(output, LoadOp.Clear, CreateRandomColor()), _ => survivingRuns++);
            ExecuteFrame(device, executor, graph);
        }

        device.WaitIdle();
        device.Release(target.Handle);

        new[] { culledRuns, survivingRuns }.Should().Equal(0, frames);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Execute_WhenConsecutiveFramesDeclareTheSameTransient_ShouldKeepItsTexture(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var target = CreateTarget(probe);
        var sample = CreatePipeline(probe, _sample, null);
        var scratchTextures = new List<TextureHandle>();
        using var executor = new RenderGraphExecutor(device);

        for (var frame = 0; frame < 2; frame++)
        {
            ExecuteFrame(device, executor, BuildClearAndSampleGraph(target, CreateRandomColor(), sample, scratchTextures.Add));
        }

        device.WaitIdle();
        device.Release(sample);
        device.Release(target.Handle);

        scratchTextures[1].Should().Be(scratchTextures[0]);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void EndState_WhenAnImportHasNoFinalState_ShouldSeedTheNextFrame(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var color = CreateRandomColor();
        var target = CreateTarget(probe);
        var historyDesc = target.Desc with { Usage = TextureUsage.RenderTarget | TextureUsage.ShaderResource };
        var history = device.CreateTexture(historyDesc, "History");
        var sample = CreatePipeline(probe, _sample, null);
        using var executor = new RenderGraphExecutor(device);

        var first = new RenderGraph();
        var written = first.ImportTexture("History", history, historyDesc, _undefined, null);
        first.AddPass("Write history", pass => pass.WriteColor(written, LoadOp.Clear, color), _ => { });
        ExecuteFrame(device, executor, first);
        var endState = executor.FindEndState(history);
        var second = new RenderGraph();
        var read = second.ImportTexture("History", history, historyDesc, endState ?? _undefined, null);
        AddSamplePass(second, read, target, sample);
        ExecuteFrame(device, executor, second);
        var texels = ReadGraphOutput(probe, target);
        device.Release(sample);
        device.Release(history);
        device.Release(target.Handle);

        endState.Should().Be(_rendered);
        texels.ShouldBeApproximately(Repeat(color, target), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Execute_WhenAPassTestsAgainstDepthAnEarlierPassWrote_ShouldKeepTheNearerColor(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var target = CreateTarget(probe);
        var nearColor = CreateRandomColor();
        var nearDepth = _faker.Random.Float(0.5f, 0.9f);
        var farDepth = nearDepth - _faker.Random.Float(0.1f, 0.4f);
        var writeDepth = CreatePipeline(probe, _fill, new DepthTest(Format.D32Float, DepthCompare.Greater, true));
        var testDepth = CreatePipeline(probe, _fill, new DepthTest(Format.D32Float, DepthCompare.Greater, false));
        using var executor = new RenderGraphExecutor(device);

        var graph = new RenderGraph();
        var output = graph.ImportTexture("Target", target.Handle, target.Desc, _undefined, _copySource);
        var depth = default(TextureRef);
        graph.AddPass(
            "Write depth",
            pass =>
            {
                depth = pass.CreateTexture("Depth", target.Desc with { Format = Format.D32Float, Usage = TextureUsage.DepthStencil });
                pass.WriteDepth(depth, LoadOp.Clear);
                pass.WriteColor(output, LoadOp.Clear, CreateRandomColor());
            },
            context => DrawQuad(context, writeDepth, new GraphProbeConstants(nearColor, 0, nearDepth)));
        graph.AddPass(
            "Test depth",
            pass =>
            {
                pass.ReadDepth(depth);
                pass.WriteColor(output, LoadOp.Load);
            },
            context => DrawQuad(context, testDepth, new GraphProbeConstants(CreateRandomColor(), 0, farDepth)));
        ExecuteFrame(device, executor, graph);
        var texels = ReadGraphOutput(probe, target);
        device.Release(writeDepth);
        device.Release(testDepth);
        device.Release(target.Handle);

        texels.ShouldBeApproximately(Repeat(nearColor, target), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Execute_WhenPassesWriteSeparateLayersOfADepthArray_ShouldSampleEachLayersDepth(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var depths = new[] { _faker.Random.Float(0.01f, 0.99f), _faker.Random.Float(0.01f, 0.99f) };
        var target = probe.CreateTexture(new TextureDesc(depths.Length, 1, 1, Format.Rgba32Float, TextureUsage.RenderTarget | TextureUsage.CopySource));
        var shadowDesc = new TextureDesc(
            _faker.Random.Int(1, 64),
            _faker.Random.Int(1, 64),
            1,
            Format.D32Float,
            TextureUsage.DepthStencil | TextureUsage.ShaderResource,
            TextureDimension.Texture2D,
            depths.Length);
        var writeDepth = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(
                probe.CompileShader(_layerVertex),
                probe.CompileShader(_layerDepth),
                [],
                CullMode.None,
                BlendMode.Opaque,
                new DepthTest(Format.D32Float, DepthCompare.Greater, true)),
            _layerDepth.Name);
        var sampleLayers = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(probe.CompileShader(_layerVertex), probe.CompileShader(_sampleLayers), [Format.Rgba32Float], CullMode.None, BlendMode.Opaque),
            _sampleLayers.Name);
        using var executor = new RenderGraphExecutor(device);

        var graph = new RenderGraph();
        var output = graph.ImportTexture("Target", target.Handle, target.Desc, _undefined, _copySource);
        var shadow = default(TextureRef);
        graph.AddPass(
            "Layer 0",
            pass =>
            {
                shadow = pass.CreateTexture("Shadow", shadowDesc);
                pass.WriteDepth(shadow.SelectLayer(0), LoadOp.Clear);
            },
            context => DrawQuad(context, writeDepth, new GraphProbeConstants(Vector4.Zero, 0, depths[0])));
        graph.AddPass(
            "Layer 1",
            pass => pass.WriteDepth(shadow.SelectLayer(1), LoadOp.Clear),
            context => DrawQuad(context, writeDepth, new GraphProbeConstants(Vector4.Zero, 0, depths[1])));
        graph.AddPass(
            "Sample layers",
            pass =>
            {
                pass.ReadTexture(shadow);
                pass.WriteColor(output, LoadOp.DontCare);
            },
            context => DrawQuad(context, sampleLayers, new GraphProbeConstants(Vector4.Zero, context.ResolveBindless(shadow).Value, 0)));
        ExecuteFrame(device, executor, graph);
        var texels = ReadGraphOutput(probe, target);
        device.Release(writeDepth);
        device.Release(sampleLayers);
        device.Release(target.Handle);

        texels.ShouldBeApproximately(depths.Select(depth => new Vector4(depth, 0f, 0f, 1f)).ToList(), DepthTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static PipelineHandle CreatePipeline(GpuProbe probe, ShaderManifestEntry pixel, DepthTest? depth) =>
        probe.Device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(probe.CompileShader(_vertex), probe.CompileShader(pixel), [Format.Rgba16Float], CullMode.None, BlendMode.Opaque, depth),
            pixel.Name);

    private static void ExecuteFrame(IGpuDevice device, RenderGraphExecutor executor, RenderGraph graph)
    {
        var commands = device.BeginFrame();
        executor.Execute(graph, commands);
        device.EndFrame(commands);
    }

    private static RenderGraph BuildClearAndSampleGraph(ProbeTexture target, Vector4 color, PipelineHandle sample, Action<TextureHandle> onScratch)
    {
        var graph = new RenderGraph();
        var output = graph.ImportTexture("Target", target.Handle, target.Desc, _undefined, _copySource);
        var scratch = default(TextureRef);
        graph.AddPass(
            "Clear scratch",
            pass =>
            {
                scratch = pass.CreateTexture("Scratch", target.Desc with { Usage = TextureUsage.RenderTarget | TextureUsage.ShaderResource });
                pass.WriteColor(scratch, LoadOp.Clear, color);
            },
            context => onScratch(context.ResolveTexture(scratch)));
        AddSamplePass(graph, scratch, output, sample);
        return graph;
    }

    private static void AddSamplePass(RenderGraph graph, TextureRef source, ProbeTexture target, PipelineHandle sample)
    {
        var output = graph.ImportTexture("Target", target.Handle, target.Desc, _undefined, _copySource);
        AddSamplePass(graph, source, output, sample);
    }

    private static void AddSamplePass(RenderGraph graph, TextureRef source, TextureRef output, PipelineHandle sample) =>
        graph.AddPass(
            "Sample",
            pass =>
            {
                pass.ReadTexture(source);
                pass.WriteColor(output, LoadOp.DontCare);
            },
            context => DrawQuad(context, sample, new GraphProbeConstants(Vector4.Zero, context.ResolveBindless(source).Value, 0)));

    private static void DrawQuad(PassContext context, PipelineHandle pipeline, GraphProbeConstants constants)
    {
        context.Commands.SetPipeline(pipeline);
        context.Commands.PushConstants(constants);
        context.Commands.Draw(3, 1, 0, 0);
    }

    private static Vector4[] ReadGraphOutput(GpuProbe probe, ProbeTexture target)
    {
        _ = target.TransitionTo(TextureState.CopySource);
        return probe.ReadTexture(target, new TextureRegion(0, 0, 0, target.Desc.Width, target.Desc.Height));
    }

    private static List<Vector4> Repeat(Vector4 color, ProbeTexture target) =>
        Enumerable.Repeat(color, target.Desc.Width * target.Desc.Height).ToList();

    private ProbeTexture CreateTarget(GpuProbe probe) =>
        probe.CreateTexture(new TextureDesc(_faker.Random.Int(1, 64), _faker.Random.Int(1, 64), 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.CopySource));

    private Vector4 CreateRandomColor() =>
        new(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float());
}
