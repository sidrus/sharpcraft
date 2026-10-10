using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// Owns the per-cluster light lists and adds the compute pass that fills them each frame.
/// </summary>
public sealed class LightClusters : IDisposable
{
    private const int ConstantBufferAlignment = 256;
    private const int LightAlignment = 16;
    private const int ThreadGroupSize = 64;
    private const long CountsSize = ClusterGrid.ClusterCount * sizeof(uint);
    private const long IndicesSize = (long)ClusterGrid.ClusterCount * ClusterGrid.MaxLightsPerCluster * sizeof(uint);
    private const BufferUsage Usage = BufferUsage.ShaderResource | BufferUsage.UnorderedAccess | BufferUsage.CopySource;

    private static readonly int _lightStride = Marshal.SizeOf<PointLight>();
    private static readonly int _groupCount = (ClusterGrid.ClusterCount + ThreadGroupSize - 1) / ThreadGroupSize;
    private static readonly ComputePipelineKey _pipeline = new("cluster_cull_cs");
    private static readonly BufferAccess _shadingRead = new(BarrierSync.PixelShading, BarrierAccess.ShaderResource);
    private static readonly BufferDesc _countsDesc = new(CountsSize, 0, Usage, MemoryKind.DeviceLocal);
    private static readonly BufferDesc _indicesDesc = new(IndicesSize, 0, Usage, MemoryKind.DeviceLocal);

    private readonly IGpuDevice _device;
    private readonly PipelineLibrary _pipelines;
    private readonly BufferHandle _counts;
    private readonly BufferHandle _indices;
    private readonly BindlessIndex _countsRead;
    private readonly BindlessIndex _countsWrite;
    private readonly BindlessIndex _indicesRead;
    private readonly BindlessIndex _indicesWrite;

    /// <summary>
    /// Creates the count and index buffers with a raw read view and a raw write view each.
    /// </summary>
    public LightClusters(IGpuDevice device, PipelineLibrary pipelines)
    {
        _device = device;
        _pipelines = pipelines;
        _counts = device.CreateBuffer(_countsDesc, "Cluster light counts");
        _indices = device.CreateBuffer(_indicesDesc, "Cluster light indices");
        _countsRead = device.CreateShaderResourceView(_counts, new BufferViewDesc(BufferViewKind.Raw, 0, CountsSize));
        _countsWrite = device.CreateUnorderedAccessView(_counts, new BufferViewDesc(BufferViewKind.Raw, 0, CountsSize));
        _indicesRead = device.CreateShaderResourceView(_indices, new BufferViewDesc(BufferViewKind.Raw, 0, IndicesSize));
        _indicesWrite = device.CreateUnorderedAccessView(_indices, new BufferViewDesc(BufferViewKind.Raw, 0, IndicesSize));
    }

    /// <summary>
    /// Uploads the frame's lights and adds the "Light clusters" compute pass, which leaves both buffers readable at pixel shading.
    /// Call between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>.
    /// </summary>
    public ClusterLightViews AddPass(RenderGraph graph, LightClusterFrame frame)
    {
        var lightCount = Math.Min(frame.Lights.Count, ClusterGrid.MaxLights);
        var lights = WriteLights(frame.Lights, lightCount);
        var constants = new ClusterCullConstants
        {
            View = frame.View,
            TanHalfFov = new Vector2(1f / frame.Projection.M11, 1f / frame.Projection.M22),
            LightsIndex = lights.RawView.Value,
            LightsByteOffset = (uint)lights.Offset,
            LightCount = (uint)lightCount,
            CountsIndex = _countsWrite.Value,
            IndicesIndex = _indicesWrite.Value
        };
        var allocation = _device.AllocateUpload(Marshal.SizeOf<ClusterCullConstants>(), ConstantBufferAlignment);
        MemoryMarshal.Write(allocation.Span, in constants);

        var counts = graph.ImportBuffer("Cluster light counts", _counts, _countsDesc, _shadingRead, _shadingRead);
        var indices = graph.ImportBuffer("Cluster light indices", _indices, _indicesDesc, _shadingRead, _shadingRead);
        graph.AddPass(
            "Light clusters",
            pass =>
            {
                pass.WriteBuffer(counts);
                pass.WriteBuffer(indices);
            },
            context =>
            {
                context.Commands.SetPipeline(_pipelines.Get(_pipeline));
                context.Commands.SetConstantBuffer(allocation);
                context.Commands.Dispatch(_groupCount, 1, 1);
            });

        return new ClusterLightViews(lights.RawView, (int)lights.Offset, _countsRead, _indicesRead, counts, indices);
    }

    /// <summary>
    /// Releases both buffers and their views.
    /// </summary>
    public void Dispose()
    {
        _device.Release(_countsRead);
        _device.Release(_countsWrite);
        _device.Release(_indicesRead);
        _device.Release(_indicesWrite);
        _device.Release(_counts);
        _device.Release(_indices);
    }

    private UploadAllocation WriteLights(IReadOnlyList<PointLightData> lights, int lightCount)
    {
        var allocation = _device.AllocateUpload(Math.Max(lightCount, 1) * _lightStride, LightAlignment);
        var span = allocation.Span;
        for (var index = 0; index < lightCount; index++)
        {
            var light = lights[index];
            var record = new PointLight
            {
                Position = light.Position,
                Range = light.Range,
                Color = light.Color,
                Intensity = light.Intensity,
                Attenuation = new Vector3(light.Constant, light.Linear, light.Quadratic)
            };
            MemoryMarshal.Write(span[(index * _lightStride)..], in record);
        }

        return allocation;
    }
}
