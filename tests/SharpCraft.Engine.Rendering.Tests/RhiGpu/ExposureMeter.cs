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
/// Runs one frame of <see cref="HistogramExposure"/> from its seed over an <see cref="ExposureScene"/> and reads the adapted gain back.
/// </summary>
/// <param name="device">The device under test.</param>
public sealed class ExposureMeter(IGpuDevice device)
{
    private const int SceneSize = 64;
    private const int GainSize = sizeof(float);

    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly ShaderManifestEntry _loadExposure = new("exposure_load_cs", "ExposureLoad.hlsl", "CSMain", ShaderStage.Compute, []);
    private static readonly TextureAccess _copied = new(BarrierSync.Copy, BarrierAccess.CopyDest, TextureLayout.CopyDest);
    private static readonly BufferAccess _computeWrite = new(BarrierSync.ComputeShading, BarrierAccess.UnorderedAccess);
    private static readonly BufferDesc _loadedDesc = new(GainSize, 0, BufferUsage.UnorderedAccess | BufferUsage.CopySource, MemoryKind.DeviceLocal);

    /// <summary>
    /// Meters the scene within the full EV100 range and adapts the seed gain of 1 toward it by <paramref name="timeCoefficient"/>.
    /// Call between frames.
    /// </summary>
    /// <param name="scene">The scene.</param>
    /// <param name="timeCoefficient">The fraction of the way the gain moves toward its target.</param>
    /// <returns>The adapted gain as stored and as <c>LoadExposure</c> reads it.</returns>
    public ExposureReading Adapt(ExposureScene scene, float timeCoefficient)
    {
        var probe = new GpuProbe(device);
        var sceneTexture = probe.CreateTexture(new TextureDesc(SceneSize, SceneSize, 1, Format.Rgba32Float, TextureUsage.ShaderResource | TextureUsage.CopyDest));
        probe.WriteTexture(sceneTexture, [CreateTexels(scene)]);
        var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, device.Backend));
        var executor = new RenderGraphExecutor(device);
        var exposure = new HistogramExposure(device, pipelines);
        var loadPipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_loadExposure)), _loadExposure.Name);
        var loaded = device.CreateBuffer(_loadedDesc, "Loaded exposure");
        var loadedView = device.CreateUnorderedAccessView(loaded, new BufferViewDesc(BufferViewKind.Raw, 0, GainSize));
        var readback = device.CreateBuffer(new BufferDesc(GainSize * 2, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Exposure readback");

        var commands = device.BeginFrame();
        var graph = new RenderGraph();
        var sceneColor = graph.ImportTexture("Scene color", sceneTexture.Handle, sceneTexture.Desc, _copied, null);
        var frame = new ExposureFrame(sceneColor, SceneSize, SceneSize, PhysicalCamera.MinEv100, PhysicalCamera.MaxEv100, 1.0f / scene.PreExposure, timeCoefficient);
        var views = exposure.AddPasses(graph, frame);
        var loadedRef = graph.ImportBuffer("Loaded exposure", loaded, _loadedDesc, _computeWrite, null);
        graph.AddPass(
            "Load exposure",
            pass =>
            {
                pass.ReadBuffer(views.Buffer, BarrierSync.ComputeShading);
                pass.WriteBuffer(loadedRef);
            },
            context =>
            {
                context.Commands.SetPipeline(loadPipeline);
                context.Commands.PushConstants(new ExposureLoadConstants(views.View.Value, loadedView.Value));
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
                context.Commands.CopyBuffer(context.ResolveBuffer(views.Buffer), 0, readback, 0, GainSize);
                context.Commands.CopyBuffer(loaded, 0, readback, GainSize, GainSize);
            });
        executor.Execute(graph, commands);
        device.EndFrame(commands);
        device.WaitIdle();

        var gains = MemoryMarshal.Cast<byte, float>(device.MapBuffer(readback));
        var reading = new ExposureReading(gains[0], gains[1]);
        executor.Dispose();
        exposure.Dispose();
        pipelines.Dispose();
        device.Release(loadPipeline);
        device.Release(loadedView);
        device.Release(loaded);
        device.Release(readback);
        device.Release(sceneTexture.Handle);
        return reading;
    }

    private static byte[] CreateTexels(ExposureScene scene)
    {
        var texels = new Vector4[SceneSize * SceneSize];
        for (var row = 0; row < SceneSize; row++)
        {
            var luminance = row < SceneSize / 2 ? scene.TopLuminance : scene.BottomLuminance;
            texels.AsSpan(row * SceneSize, SceneSize).Fill(new Vector4(luminance, luminance, luminance, 1.0f));
        }

        return MemoryMarshal.AsBytes(texels.AsSpan()).ToArray();
    }
}
