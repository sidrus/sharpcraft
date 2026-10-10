using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Exposure;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Runs frames of one <see cref="HistogramExposure"/> over <see cref="ExposureScene"/>s and reads the adapted exposure back after each.
/// </summary>
public sealed class ExposureMeter : IDisposable
{
    /// <summary>
    /// The width and height of the metered scene in texels.
    /// </summary>
    public const int SceneSize = 64;

    private const int ExposureSize = sizeof(float);

    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly ShaderManifestEntry _loadExposure = new("exposure_load_cs", "ExposureLoad.hlsl", "CSMain", ShaderStage.Compute, []);
    private static readonly TextureAccess _copied = new(BarrierSync.Copy, BarrierAccess.CopyDest, TextureLayout.CopyDest);
    private static readonly BufferAccess _computeWrite = new(BarrierSync.ComputeShading, BarrierAccess.UnorderedAccess);
    private static readonly BufferDesc _loadedDesc = new(ExposureSize, 0, BufferUsage.UnorderedAccess | BufferUsage.CopySource, MemoryKind.DeviceLocal);

    private readonly IGpuDevice _device;
    private readonly GpuProbe _probe;
    private readonly PipelineLibrary _pipelines;
    private readonly RenderGraphExecutor _executor;
    private readonly HistogramExposure _exposure;
    private readonly PipelineHandle _loadPipeline;
    private readonly BufferHandle _loaded;
    private readonly BindlessIndex _loadedView;
    private readonly BufferHandle _readback;

    /// <summary>
    /// Creates the auto-exposure and the buffers its readings are copied through.
    /// </summary>
    /// <param name="device">The device under test.</param>
    public ExposureMeter(IGpuDevice device)
    {
        _device = device;
        _probe = new GpuProbe(device);
        _pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, device.Backend));
        _executor = new RenderGraphExecutor(device);
        _exposure = new HistogramExposure(device, _pipelines);
        _loadPipeline = device.CreateComputePipeline(new ComputePipelineDesc(_probe.CompileShader(_loadExposure)), _loadExposure.Name);
        _loaded = device.CreateBuffer(_loadedDesc, "Loaded exposure");
        _loadedView = device.CreateUnorderedAccessView(_loaded, new BufferViewDesc(BufferViewKind.Raw, 0, ExposureSize));
        _readback = device.CreateBuffer(new BufferDesc(ExposureSize * 2, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Exposure reading");
    }

    /// <summary>
    /// Meters one frame of the scene within the full EV100 range, adapting the stored exposure toward it by <paramref name="timeCoefficient"/>.
    /// Call between frames.
    /// </summary>
    /// <param name="scene">The scene.</param>
    /// <param name="timeCoefficient">The fraction of the way the exposure moves toward its target.</param>
    /// <returns>The adapted exposure as stored and as <c>LoadExposure</c> reads it, and the completed exposure read before metering.</returns>
    public ExposureReading Adapt(ExposureScene scene, float timeCoefficient)
    {
        var sceneTexture = _probe.CreateTexture(new TextureDesc(SceneSize, SceneSize, 1, Format.Rgba32Float, TextureUsage.ShaderResource | TextureUsage.CopyDest));
        _probe.WriteTexture(sceneTexture, [CreateTexels(scene)]);

        var commands = _device.BeginFrame();
        var completed = _exposure.ReadCompletedExposure();
        var graph = new RenderGraph();
        var sceneColor = graph.ImportTexture("Scene color", sceneTexture.Handle, sceneTexture.Desc, _copied, null);
        var frame = new ExposureFrame(sceneColor, SceneSize, SceneSize, PhysicalCamera.MinEv100, PhysicalCamera.MaxEv100, 1.0f / scene.PreExposure, timeCoefficient);
        var views = _exposure.AddPasses(graph, frame);
        var loadedRef = graph.ImportBuffer("Loaded exposure", _loaded, _loadedDesc, _computeWrite, _computeWrite);
        graph.AddPass(
            "Load exposure",
            pass =>
            {
                pass.ReadBuffer(views.Buffer, BarrierSync.ComputeShading);
                pass.WriteBuffer(loadedRef);
            },
            context =>
            {
                context.Commands.SetPipeline(_loadPipeline);
                context.Commands.PushConstants(new ExposureLoadConstants(views.View.Value, _loadedView.Value));
                context.Commands.Dispatch(1, 1, 1);
            });
        graph.AddPass(
            "Readback",
            pass =>
            {
                pass.CopySource(views.Buffer);
                pass.CopySource(loadedRef);
                pass.MarkSideEffects();
            },
            context =>
            {
                context.Commands.CopyBuffer(context.ResolveBuffer(views.Buffer), 0, _readback, 0, ExposureSize);
                context.Commands.CopyBuffer(_loaded, 0, _readback, ExposureSize, ExposureSize);
            });
        _executor.Execute(graph, commands);
        _device.EndFrame(commands);
        _device.WaitIdle();

        var exposures = MemoryMarshal.Cast<byte, float>(_device.MapBuffer(_readback));
        var reading = new ExposureReading(exposures[0], exposures[1], completed);
        _device.Release(sceneTexture.Handle);
        return reading;
    }

    /// <summary>
    /// Releases the auto-exposure, the pipelines, and the reading buffers.
    /// </summary>
    public void Dispose()
    {
        _executor.Dispose();
        _exposure.Dispose();
        _pipelines.Dispose();
        _device.Release(_loadPipeline);
        _device.Release(_loadedView);
        _device.Release(_loaded);
        _device.Release(_readback);
    }

    private static byte[] CreateTexels(ExposureScene scene)
    {
        var texels = new Vector4[SceneSize * SceneSize];
        for (var row = 0; row < SceneSize; row++)
        {
            var luminance = row < scene.TopRows ? scene.TopLuminance : scene.BottomLuminance;
            texels.AsSpan(row * SceneSize, SceneSize).Fill(new Vector4(luminance, luminance, luminance, 1.0f));
        }

        return MemoryMarshal.AsBytes(texels.AsSpan()).ToArray();
    }
}
