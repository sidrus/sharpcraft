using System.Runtime.InteropServices;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Uploads an occupancy clipmap, then dispatches the entries of <c>SkyVisibilityProbe.hlsl</c> against it with their constants
/// bound at <c>b1</c>.
/// </summary>
public sealed class SkyVisibilityProbeRig : IDisposable
{
    private const int ConstantBufferAlignment = 256;

    private readonly IGpuDevice _device;
    private readonly OccupancyBuffer _occupancy;
    private readonly Dictionary<SkyVisibilityProbeEntry, PipelineHandle> _pipelines = [];

    /// <summary>
    /// Uploads <paramref name="words"/> to <paramref name="device"/>.
    /// </summary>
    public SkyVisibilityProbeRig(IGpuDevice device, OccupancyClipmapWords words)
    {
        _device = device;
        _occupancy = words.Upload(device);
    }

    /// <summary>
    /// Returns <c>TraceOccupancy</c> from the constants' position along their direction.
    /// </summary>
    public float Trace(SkyVisibilityProbeConstants constants) => Run(SkyVisibilityProbeEntry.Trace, constants);

    /// <summary>
    /// Returns <c>EvaluateSkyVisibility</c> at the constants' position about their direction as the normal.
    /// </summary>
    public float EvaluateVisibility(SkyVisibilityProbeConstants constants) => Run(SkyVisibilityProbeEntry.Visibility, constants);

    /// <summary>
    /// Releases the probe pipelines and the clipmap.
    /// </summary>
    public void Dispose()
    {
        foreach (var pipeline in _pipelines.Values)
        {
            _device.Release(pipeline);
        }

        _pipelines.Clear();
        _occupancy.Dispose();
    }

    private float Run(SkyVisibilityProbeEntry entry, SkyVisibilityProbeConstants constants)
    {
        var pipeline = CreatePipeline(entry);
        var stored = new StorageReadback(_device).Read((commands, output) =>
        {
            var upload = _device.AllocateUpload(Marshal.SizeOf<SkyVisibilityProbeConstants>(), ConstantBufferAlignment);
            var bound = constants with { BufferIndex = _occupancy.Index, OutputIndex = output };
            MemoryMarshal.Write(upload.Span, in bound);
            commands.SetPipeline(pipeline);
            commands.SetConstantBuffer(upload);
            commands.Dispatch(1, 1, 1);
        });
        return stored.X;
    }

    private PipelineHandle CreatePipeline(SkyVisibilityProbeEntry entry)
    {
        if (_pipelines.TryGetValue(entry, out var existing))
        {
            return existing;
        }

        var manifestEntry = new ShaderManifestEntry($"sky_visibility_probe_{entry}", "SkyVisibilityProbe.hlsl", $"CS{entry}", ShaderStage.Compute, []);
        var pipeline = _device.CreateComputePipeline(new ComputePipelineDesc(new GpuProbe(_device).CompileShader(manifestEntry)), manifestEntry.Name);
        _pipelines[entry] = pipeline;
        return pipeline;
    }
}
