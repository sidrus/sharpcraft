using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Exposure;

/// <summary>
/// Owns the luminance histogram and the adapted exposure, and adds the compute passes that meter the scene and adapt toward it each frame.
/// </summary>
public sealed class HistogramExposure : IDisposable
{
    /// <summary>
    /// The log2 of the darkest pre-exposed luminance the histogram bins.
    /// </summary>
    public const float MinLogLuminance = -8.0f;

    /// <summary>
    /// The log2 of the brightest pre-exposed luminance the histogram bins.
    /// </summary>
    public const float MaxLogLuminance = 4.0f;

    /// <summary>
    /// The fraction of the histogram weight, counted from the darkest bin, below which the metering leaves the weight out.
    /// </summary>
    public const float MeteringLowPercentile = 0.1f;

    /// <summary>
    /// The fraction of the histogram weight, counted from the darkest bin, above which the metering leaves the weight out.
    /// </summary>
    public const float MeteringHighPercentile = 0.9f;

    private const float LogLuminanceRange = MaxLogLuminance - MinLogLuminance;
    private const int BinCount = 256;
    private const int ThreadGroupSize = 16;
    private const int HistogramSize = BinCount * sizeof(uint);
    private const int ExposureSize = sizeof(float);
    private const int UploadAlignment = 16;
    private const float SeedExposure = 0.0f;
    private const BufferUsage Usage = BufferUsage.ShaderResource | BufferUsage.UnorderedAccess | BufferUsage.CopyDest | BufferUsage.CopySource;

    private static readonly ComputePipelineKey _histogramPipeline = new("exposure_histogram_cs");
    private static readonly ComputePipelineKey _averagePipeline = new("exposure_average_cs");
    private static readonly BufferAccess _computeWrite = new(BarrierSync.ComputeShading, BarrierAccess.UnorderedAccess);
    private static readonly BufferAccess _shadingRead = new(BarrierSync.PixelShading, BarrierAccess.ShaderResource);
    private static readonly BufferDesc _histogramDesc = new(HistogramSize, 0, Usage, MemoryKind.DeviceLocal);
    private static readonly BufferDesc _exposureDesc = new(ExposureSize, 0, Usage, MemoryKind.DeviceLocal);
    private static readonly BufferDesc _readbackDesc = new(ExposureSize, 0, BufferUsage.CopyDest, MemoryKind.Readback);

    private readonly IGpuDevice _device;
    private readonly PipelineLibrary _pipelines;
    private readonly BufferHandle _histogram;
    private readonly BufferHandle _exposure;
    private readonly BindlessIndex _histogramRead;
    private readonly BindlessIndex _histogramWrite;
    private readonly BindlessIndex _exposureRead;
    private readonly BindlessIndex _exposureWrite;
    private readonly BufferHandle[] _readbacks;
    private long _addCount;

    /// <summary>
    /// Creates the histogram and exposure buffers with a raw read view and a raw write view each, and two readback buffers for the exposure.
    /// </summary>
    public HistogramExposure(IGpuDevice device, PipelineLibrary pipelines)
    {
        _device = device;
        _pipelines = pipelines;
        _histogram = device.CreateBuffer(_histogramDesc, "Exposure histogram");
        _exposure = device.CreateBuffer(_exposureDesc, "Exposure");
        _histogramRead = device.CreateShaderResourceView(_histogram, new BufferViewDesc(BufferViewKind.Raw, 0, HistogramSize));
        _histogramWrite = device.CreateUnorderedAccessView(_histogram, new BufferViewDesc(BufferViewKind.Raw, 0, HistogramSize));
        _exposureRead = device.CreateShaderResourceView(_exposure, new BufferViewDesc(BufferViewKind.Raw, 0, ExposureSize));
        _exposureWrite = device.CreateUnorderedAccessView(_exposure, new BufferViewDesc(BufferViewKind.Raw, 0, ExposureSize));
        _readbacks = [device.CreateBuffer(_readbackDesc, "Exposure readback 0"), device.CreateBuffer(_readbackDesc, "Exposure readback 1")];
    }

    /// <summary>
    /// Adds the "Exposure histogram", "Exposure average", and "Exposure readback" passes, preceded on the first call by the "Exposure reset" pass that seeds
    /// both buffers. Call between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>, at most once per frame.
    /// </summary>
    public ExposureViews AddPasses(RenderGraph graph, ExposureFrame frame)
    {
        var histogram = graph.ImportBuffer("Exposure histogram", _histogram, _histogramDesc, _computeWrite, _computeWrite);
        var exposure = graph.ImportBuffer("Exposure", _exposure, _exposureDesc, _shadingRead, _shadingRead);
        if (_addCount == 0)
        {
            AddReset(graph, histogram, exposure);
        }

        var histogramConstants = new ExposureHistogramConstants
        {
            HistogramIndex = _histogramWrite.Value,
            MinLogLuminance = MinLogLuminance,
            InverseLogLuminanceRange = 1.0f / LogLuminanceRange,
            Width = (uint)frame.Width,
            Height = (uint)frame.Height
        };
        graph.AddPass(
            "Exposure histogram",
            pass =>
            {
                pass.ReadTexture(frame.SceneColor, BarrierSync.ComputeShading);
                pass.WriteBuffer(histogram);
            },
            context =>
            {
                var constants = histogramConstants with { SceneIndex = context.ResolveBindless(frame.SceneColor).Value };
                context.Commands.SetPipeline(_pipelines.Get(_histogramPipeline));
                context.Commands.PushConstants(constants);
                context.Commands.Dispatch(CountGroups(frame.Width), CountGroups(frame.Height), 1);
            });

        var averageConstants = new ExposureAverageConstants
        {
            HistogramIndex = _histogramWrite.Value,
            ExposureIndex = _exposureWrite.Value,
            MinLogLuminance = MinLogLuminance,
            LogLuminanceRange = LogLuminanceRange,
            TimeCoefficient = frame.TimeCoefficient,
            InversePreExposure = frame.InversePreExposure,
            MinEv100 = frame.MinEv100,
            MaxEv100 = frame.MaxEv100,
            LowPercentile = MeteringLowPercentile,
            HighPercentile = MeteringHighPercentile
        };
        graph.AddPass(
            "Exposure average",
            pass =>
            {
                pass.WriteBuffer(histogram);
                pass.WriteBuffer(exposure);
            },
            context =>
            {
                context.Commands.SetPipeline(_pipelines.Get(_averagePipeline));
                context.Commands.PushConstants(averageConstants);
                context.Commands.Dispatch(1, 1, 1);
            });

        var readback = _readbacks[_addCount % _readbacks.Length];
        graph.AddPass(
            "Exposure readback",
            pass =>
            {
                pass.CopySource(exposure);
                pass.MarkSideEffects();
            },
            context => context.Commands.CopyBuffer(_exposure, 0, readback, 0, ExposureSize));

        _addCount++;
        return new ExposureViews(exposure, _exposureRead);
    }

    /// <summary>
    /// Returns the adapted absolute exposure that <see cref="AddPasses"/> wrote two calls earlier, or null before the second call.
    /// Call after <see cref="IGpuDevice.BeginFrame"/> and before this frame's <see cref="AddPasses"/>, with at most one <see cref="AddPasses"/> per frame,
    /// so the frame that wrote the value has completed.
    /// </summary>
    public float? ReadCompletedExposure() =>
        _addCount < _readbacks.Length ? null : MemoryMarshal.Read<float>(_device.MapBuffer(_readbacks[_addCount % _readbacks.Length]));

    /// <summary>
    /// Releases the buffers and their views.
    /// </summary>
    public void Dispose()
    {
        _device.Release(_histogramRead);
        _device.Release(_histogramWrite);
        _device.Release(_exposureRead);
        _device.Release(_exposureWrite);
        _device.Release(_histogram);
        _device.Release(_exposure);
        foreach (var readback in _readbacks)
        {
            _device.Release(readback);
        }
    }

    private static int CountGroups(int texels) => (texels + ThreadGroupSize - 1) / ThreadGroupSize;

    private void AddReset(RenderGraph graph, BufferRef histogram, BufferRef exposure)
    {
        var seed = _device.AllocateUpload(HistogramSize + ExposureSize, UploadAlignment);
        seed.Span[..HistogramSize].Clear();
        MemoryMarshal.Write(seed.Span[HistogramSize..], SeedExposure);
        graph.AddPass(
            "Exposure reset",
            pass =>
            {
                pass.CopyDest(histogram);
                pass.CopyDest(exposure);
            },
            context =>
            {
                context.Commands.CopyBuffer(seed.Buffer, seed.Offset, _histogram, 0, HistogramSize);
                context.Commands.CopyBuffer(seed.Buffer, seed.Offset + HistogramSize, _exposure, 0, ExposureSize);
            });
    }
}
