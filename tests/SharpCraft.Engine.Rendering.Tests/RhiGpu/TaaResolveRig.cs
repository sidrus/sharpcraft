using System.Numerics;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.Temporal;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using SharpCraft.Sdk.UI;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Runs one frame per call through <see cref="TaaGraphPass"/> over a cleared depth from a static camera with an identity view and a
/// reversed-Z perspective projection, copying the resolved texture into an <see cref="Format.Rgba32Float"/> target that
/// <see cref="ReadOutput"/> reads back.
/// </summary>
public sealed class TaaResolveRig : IDisposable
{
    private const float FieldOfView = MathF.PI / 2.0f;
    private const float NearPlane = 0.1f;

    private static readonly ShaderManifestEntry _vertex = new("graph_probe_vs", "GraphProbe.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _sample = new("graph_probe_sample_ps", "GraphProbe.hlsl", "PSSample", ShaderStage.Pixel, []);
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copyDest = new(BarrierSync.Copy, BarrierAccess.CopyDest, TextureLayout.CopyDest);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);

    private readonly IGpuDevice _device;
    private readonly GpuProbe _probe;
    private readonly PipelineLibrary _pipelines;
    private readonly RenderGraphExecutor _executor;
    private readonly PipelineHandle _copy;
    private ProbeTexture? _output;

    /// <summary>
    /// Creates the pipelines, the executor, and an unprepared history on the device.
    /// </summary>
    public TaaResolveRig(IGpuDevice device)
    {
        _device = device;
        _probe = new GpuProbe(device);
        _pipelines = new PipelineLibrary(device, new ShaderLibrary(Path.Combine(AppContext.BaseDirectory, "Shaders"), device.Backend));
        _executor = new RenderGraphExecutor(device);
        _copy = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(_probe.CompileShader(_vertex), _probe.CompileShader(_sample), [Format.Rgba32Float], CullMode.None, BlendMode.Opaque),
            _sample.Name);
        History = new TemporalHistory(device);
    }

    /// <summary>
    /// The history every frame resolves through.
    /// </summary>
    public TemporalHistory History { get; }

    /// <summary>
    /// The NDC jitter every later frame renders with, applied to the frame's projection the way <see cref="SceneRenderer"/> applies it.
    /// </summary>
    public Vector2 Jitter { get; set; }

    /// <summary>
    /// The pre-exposure every later frame is resolved at.
    /// </summary>
    public float PreExposure { get; set; } = 1.0f;

    /// <summary>
    /// Resolves a frame whose scene color is cleared to the color.
    /// </summary>
    public void ResolveClearColor(Extent2D size, Vector4 color) =>
        Resolve(
            size,
            (graph, colorDesc) =>
            {
                var current = default(TextureRef);
                graph.AddPass(
                    "Scene color",
                    pass =>
                    {
                        current = pass.CreateTexture("Scene color", colorDesc);
                        pass.WriteColor(current, LoadOp.Clear, color);
                    },
                    _ => { });
                return current;
            });

    /// <summary>
    /// Resolves a frame whose scene color is a texture that <see cref="GpuProbe.WriteTexture"/> filled or an earlier frame read.
    /// </summary>
    public void ResolveTexture(ProbeTexture current) =>
        Resolve(
            new Extent2D(current.Desc.Width, current.Desc.Height),
            (graph, _) => graph.ImportTexture("Scene color", current.Handle, current.Desc, _executor.FindEndState(current.Handle) ?? _copyDest, null));

    /// <summary>
    /// Reads back every texel of the last frame's resolved texture in row-major order.
    /// </summary>
    public Vector4[] ReadOutput()
    {
        var output = _output ?? throw new InvalidOperationException("No frame has been resolved.");
        _ = output.TransitionTo(TextureState.CopySource);
        return _probe.ReadTexture(output, new TextureRegion(0, 0, 0, output.Desc.Width, output.Desc.Height));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_output is { } output)
        {
            _device.Release(output.Handle);
        }

        _device.Release(_copy);
        History.Dispose();
        _executor.Dispose();
        _pipelines.Dispose();
    }

    private RenderContext CreateContext(Extent2D size)
    {
        var context = RenderContextBuilder.Build(
            view: Matrix4x4.Identity,
            projection: ReversedZ.InfinitePerspective(FieldOfView, (float)size.Width / size.Height, NearPlane),
            cameraPosition: Vector3.Zero,
            fogColor: Vector3.One,
            viewDistance: 128.0f,
            screenWidth: size.Width,
            screenHeight: size.Height,
            sun: new DirectionalLightData(-Vector3.UnitY, Vector3.One, DaylightModel.DirectNormalIlluminance(MathF.PI / 2.0f)),
            pointLights: [],
            isUnderwater: false,
            time: 0.0f,
            settings: new GraphicsSettings(),
            atmosphereRayleigh: 1.0f,
            atmosphereMie: 1.0f,
            atmosphereOzone: 1.0f,
            atmosphereMieG: 0.8f,
            adaptedExposure: null);
        return context with { Lighting = context.Lighting with { PreExposure = PreExposure } };
    }

    private void Resolve(Extent2D size, Func<RenderGraph, TextureDesc, TextureRef> addCurrent)
    {
        var output = PrepareOutput(size);
        var colorDesc = new TextureDesc(size.Width, size.Height, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.ShaderResource);
        var depthDesc = colorDesc with { Format = Format.D32Float, Usage = TextureUsage.DepthStencil | TextureUsage.ShaderResource };
        var context = CreateContext(size);

        var commands = _device.BeginFrame();
        var graph = new RenderGraph();
        var current = addCurrent(graph, colorDesc);
        var depth = default(TextureRef);
        graph.AddPass(
            "Scene depth",
            pass =>
            {
                depth = pass.CreateTexture("Scene depth", depthDesc);
                pass.WriteDepth(depth, LoadOp.Clear);
            },
            _ => { });
        var camera = context.Camera;
        var frameCamera = new FrameCamera(camera.View * TemporalJitter.Apply(camera.Projection, Jitter), camera.ViewProjection, camera.ViewProjection, Jitter, 1.0f);
        var frameConstants = FrameConstantsUpload.Write(_device, FrameConstantsUpload.Create(context, new FrameLighting(null, null, null, null, 0), frameCamera));
        var scene = new ScenePass(graph, _pipelines, frameConstants, context);
        var resolved = TaaGraphPass.Add(scene, new TaaDraw(current, depth, History));
        var target = graph.ImportTexture("Readback", output.Handle, output.Desc, _undefined, _copySource);
        graph.AddPass(
            "Readback",
            pass =>
            {
                pass.ReadTexture(resolved);
                pass.WriteColor(target, LoadOp.DontCare);
            },
            passContext =>
            {
                passContext.Commands.SetPipeline(_copy);
                passContext.Commands.PushConstants(new GraphProbeConstants(Vector4.Zero, passContext.ResolveBindless(resolved).Value, 0.0f));
                passContext.Commands.Draw(3, 1, 0, 0);
            });
        _executor.Execute(graph, commands);
        _device.EndFrame(commands);
    }

    private ProbeTexture PrepareOutput(Extent2D size)
    {
        if (_output is { } existing && existing.Desc.Width == size.Width && existing.Desc.Height == size.Height)
        {
            return existing;
        }

        if (_output is { } replaced)
        {
            _device.Release(replaced.Handle);
        }

        var output = _probe.CreateTexture(new TextureDesc(size.Width, size.Height, 1, Format.Rgba32Float, TextureUsage.RenderTarget | TextureUsage.CopySource));
        _output = output;
        return output;
    }
}
