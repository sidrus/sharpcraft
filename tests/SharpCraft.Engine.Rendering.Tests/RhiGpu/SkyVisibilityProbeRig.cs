using System.Runtime.InteropServices;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Dispatches the entries of <c>SkyVisibilityProbe.hlsl</c> against an occupancy clipmap with their constants bound at <c>b1</c>.
/// </summary>
public sealed class SkyVisibilityProbeRig : IDisposable
{
    private const int ConstantBufferAlignment = 256;

    private readonly IGpuDevice _device;
    private readonly OccupancyBuffer? _ownedOccupancy;
    private readonly uint _occupancyIndex;
    private readonly Dictionary<SkyVisibilityProbeEntry, PipelineHandle> _pipelines = [];

    /// <summary>
    /// Uploads <paramref name="words"/> to <paramref name="device"/>.
    /// </summary>
    public SkyVisibilityProbeRig(IGpuDevice device, OccupancyClipmapWords words)
    {
        _device = device;
        _ownedOccupancy = words.Upload(device);
        _occupancyIndex = _ownedOccupancy.Index;
    }

    /// <summary>
    /// Traces the clipmap already uploaded behind <paramref name="occupancy"/>, which the caller keeps owning.
    /// </summary>
    public SkyVisibilityProbeRig(IGpuDevice device, BindlessIndex occupancy)
    {
        _device = device;
        _occupancyIndex = occupancy.Value;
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
    /// Releases the probe pipelines and the clipmap the rig uploaded.
    /// </summary>
    public void Dispose()
    {
        foreach (var pipeline in _pipelines.Values)
        {
            _device.Release(pipeline);
        }

        _pipelines.Clear();
        _ownedOccupancy?.Dispose();
    }

    private float Run(SkyVisibilityProbeEntry entry, SkyVisibilityProbeConstants constants)
    {
        var pipeline = CreatePipeline(entry);
        var stored = new StorageReadback(_device).Read((commands, output) =>
        {
            var upload = _device.AllocateUpload(Marshal.SizeOf<SkyVisibilityProbeConstants>(), ConstantBufferAlignment);
            var bound = constants with { BufferIndex = _occupancyIndex, OutputIndex = output };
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
