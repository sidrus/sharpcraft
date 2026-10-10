using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.ScreenSpace;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Builds the Hi-Z pyramid through <see cref="HiZGraphPass"/> from a depth image or a drawn depth, and reads its mips back or traces
/// <c>HiZTraceProbe.hlsl</c> over it.
/// </summary>
public sealed class HiZRig : IDisposable
{
    private const int GroupSize = 8;

    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copyDest = new(BarrierSync.Copy, BarrierAccess.CopyDest, TextureLayout.CopyDest);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);
    private static readonly ShaderManifestEntry _mipLoad = new("hiz_mip_load_cs", "HiZMipLoad.hlsl", "CSMain", ShaderStage.Compute, []);
    private static readonly ShaderManifestEntry _trace = new("hiz_trace_probe_cs", "HiZTraceProbe.hlsl", "CSMain", ShaderStage.Compute, []);
    private static readonly ShaderManifestEntry _depthQuadVertex = new("depth_quad_vs", "DepthQuad.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _depthQuadPixel = new("depth_quad_ps", "DepthQuad.hlsl", "PSMain", ShaderStage.Pixel, []);

    private readonly IGpuDevice _device;
    private readonly GpuProbe _probe;
    private readonly PipelineLibrary _pipelines;
    private readonly RenderGraphExecutor _executor;
    private readonly HiZBuffer _buffer;
    private readonly List<PipelineHandle> _probePipelines = [];
    private readonly List<TextureHandle> _sources = [];

    /// <summary>
    /// Creates the rig's pipelines and pyramid on <paramref name="device"/>.
    /// </summary>
    public HiZRig(IGpuDevice device)
    {
        _device = device;
        _probe = new GpuProbe(device);
        _pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, device.Backend));
        _executor = new RenderGraphExecutor(device);
        _buffer = new HiZBuffer(device);
    }

    /// <summary>
    /// Builds the pyramid from an <see cref="Format.R32Float"/> image of the depths and returns every mip, starting at mip 0.
    /// </summary>
    public IReadOnlyList<float[]> Build(Extent2D size, float[] depths)
    {
        var source = WriteSource(size, depths);
        return BuildAndRead(size, graph => graph.ImportTexture("Depth image", source.Handle, source.Desc, _copyDest, null));
    }

    /// <summary>
    /// Builds the pyramid from a <see cref="Format.D32Float"/> depth that <c>DepthQuad.hlsl</c> draws at one depth and returns every mip.
    /// </summary>
    public IReadOnlyList<float[]> BuildFromDepthQuad(Extent2D size, float depth)
    {
        var pipeline = CreateProbePipeline(_device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(
                _probe.CompileShader(_depthQuadVertex),
                _probe.CompileShader(_depthQuadPixel),
                [],
                CullMode.None,
                BlendMode.Opaque,
                new DepthTest(Format.D32Float, DepthCompare.Greater, true)),
            "Hi-Z depth quad"));
        return BuildAndRead(
            size,
            graph =>
            {
                var target = default(TextureRef);
                graph.AddPass(
                    "Depth quad",
                    pass =>
                    {
                        target = pass.CreateTexture("Depth", new TextureDesc(size.Width, size.Height, 1, Format.D32Float, TextureUsage.DepthStencil | TextureUsage.ShaderResource));
                        pass.WriteDepth(target, LoadOp.Clear);
                    },
                    context =>
                    {
                        context.Commands.SetPipeline(pipeline);
                        context.Commands.PushConstants(new DepthQuadConstants(Vector4.One, depth));
                        context.Commands.Draw(3, 1, 0, 0);
                    });
                return target;
            });
    }

    /// <summary>
    /// Builds the pyramid from an <see cref="Format.R32Float"/> image of the depths and traces one ray over it.
    /// </summary>
    public HiZTraceHit Trace(Extent2D size, float[] depths, HiZTraceProbeConstants constants)
    {
        var source = WriteSource(size, depths);
        var pipeline = CreateProbePipeline(_device.CreateComputePipeline(new ComputePipelineDesc(_probe.CompileShader(_trace)), _trace.Name));
        var stored = new StorageReadback(_device).Read((commands, output) =>
        {
            var graph = new RenderGraph();
            var depth = graph.ImportTexture("Depth image", source.Handle, source.Desc, _copyDest, null);
            var levels = HiZGraphPass.Add(CreateScene(graph, size), new HiZDraw(depth, _buffer));
            graph.AddPass(
                "Hi-Z trace",
                pass =>
                {
                    pass.ReadTexture(levels.Texture, BarrierSync.ComputeShading);
                    pass.MarkSideEffects();
                },
                context =>
                {
                    context.Commands.SetPipeline(pipeline);
                    context.Commands.PushConstants(constants with
                    {
                        BaseSize = new Vector2(levels.Size.Width, levels.Size.Height),
                        MipCount = (uint)levels.MipCount,
                        HiZIndex = context.ResolveBindless(levels.Texture).Value,
                        OutputIndex = output
                    });
                    context.Commands.Dispatch(1, 1, 1);
                });
            _executor.Execute(graph, commands);
        });
        return new HiZTraceHit(new Vector2(stored.X, stored.Y), stored.Z, (int)stored.W);
    }

    /// <summary>
    /// Releases the pyramid, the pipelines, and every source image.
    /// </summary>
    public void Dispose()
    {
        _executor.Dispose();
        _buffer.Dispose();
        _pipelines.Dispose();
        foreach (var pipeline in _probePipelines)
        {
            _device.Release(pipeline);
        }

        foreach (var source in _sources)
        {
            _device.Release(source);
        }
    }

    private static int CountGroups(int size) => ComputeGroups.Count(size, GroupSize);

    private ScenePass CreateScene(RenderGraph graph, Extent2D size) =>
        new(graph, _pipelines, default, default(RenderContext) with { Camera = new CameraData(Matrix4x4.Identity, Matrix4x4.Identity, Vector3.Zero, size.Width, size.Height) });

    private ProbeTexture WriteSource(Extent2D size, float[] depths)
    {
        var source = _probe.CreateTexture(new TextureDesc(size.Width, size.Height, 1, Format.R32Float, TextureUsage.ShaderResource | TextureUsage.CopyDest));
        _sources.Add(source.Handle);
        _probe.WriteTexture(source, [MemoryMarshal.AsBytes(depths.AsSpan()).ToArray()]);
        return source;
    }

    private PipelineHandle CreateProbePipeline(PipelineHandle pipeline)
    {
        _probePipelines.Add(pipeline);
        return pipeline;
    }

    private IReadOnlyList<float[]> BuildAndRead(Extent2D size, Func<RenderGraph, TextureRef> addDepth)
    {
        var loadPipeline = CreateProbePipeline(_device.CreateComputePipeline(new ComputePipelineDesc(_probe.CompileShader(_mipLoad)), _mipLoad.Name));
        var mipCount = HiZPyramid.CalculateMipCount(size);
        var targets = Enumerable.Range(0, mipCount)
            .Select(mip => _probe.CreateTexture(new TextureDesc(
                Math.Max(1, size.Width >> mip),
                Math.Max(1, size.Height >> mip),
                1,
                Format.R32Float,
                TextureUsage.UnorderedAccess | TextureUsage.CopySource)))
            .ToList();
        var views = targets
            .Select(target => _device.CreateUnorderedAccessView(target.Handle, new TextureViewDesc(Format.R32Float, 0, 1)))
            .ToList();

        var commands = _device.BeginFrame();
        var graph = new RenderGraph();
        var levels = HiZGraphPass.Add(CreateScene(graph, size), new HiZDraw(addDepth(graph), _buffer));
        var targetRefs = targets
            .Select((target, mip) => graph.ImportTexture($"Hi-Z mip {mip}", target.Handle, target.Desc, _undefined, _copySource))
            .ToList();
        graph.AddPass(
            "Hi-Z readback",
            pass =>
            {
                pass.ReadTexture(levels.Texture, BarrierSync.ComputeShading);
                foreach (var target in targetRefs)
                {
                    pass.ReadWriteStorage(target);
                }
            },
            context =>
            {
                var pyramid = context.ResolveBindless(levels.Texture).Value;
                context.Commands.SetPipeline(loadPipeline);
                for (var mip = 0; mip < mipCount; mip++)
                {
                    var desc = targets[mip].Desc;
                    context.Commands.PushConstants(new HiZMipLoadConstants(pyramid, views[mip].Value, (uint)mip, (uint)desc.Width, (uint)desc.Height));
                    context.Commands.Dispatch(CountGroups(desc.Width), CountGroups(desc.Height), 1);
                }
            });
        _executor.Execute(graph, commands);
        _device.EndFrame(commands);

        var mips = targets
            .Select(target =>
            {
                _ = target.TransitionTo(TextureState.CopySource);
                return _probe.ReadTexture(target, new TextureRegion(0, 0, 0, target.Desc.Width, target.Desc.Height))
                    .Select(texel => texel.X)
                    .ToArray();
            })
            .ToList();
        foreach (var view in views)
        {
            _device.Release(view);
        }

        foreach (var target in targets)
        {
            _device.Release(target.Handle);
        }

        return mips;
    }
}
