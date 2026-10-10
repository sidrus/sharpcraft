using System.Numerics;
using Microsoft.Extensions.Logging;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.SkyVisibility;

/// <summary>
/// Keeps the occupancy clipmap around the camera current with the meshed chunks and uploads its changed levels every frame.
/// </summary>
public sealed class SkyVisibilityClipmap : IDisposable
{
    private readonly OccupancyClipmap _clipmap = new();
    private readonly ChunkOccupancyStore _store;
    private readonly GpuOccupancyClipmap _gpu;

    /// <summary>
    /// Creates the clipmap buffer on <paramref name="device"/>.
    /// </summary>
    /// <param name="device">The device the clipmap buffer lives on.</param>
    /// <param name="logger">Logs occupancy builds that throw.</param>
    public SkyVisibilityClipmap(IGpuDevice device, ILogger<ChunkOccupancyStore> logger)
    {
        _store = new ChunkOccupancyStore(logger);
        _gpu = new GpuOccupancyClipmap(device);
    }

    /// <summary>
    /// The occupancy builds not yet finished.
    /// </summary>
    public int PendingChunks => _store.PendingCount;

    /// <summary>
    /// Queues occupancy builds for <paramref name="meshedChunks"/>, applies the finished builds, drops the chunks not in
    /// <paramref name="loadedChunks"/>, recenters on <paramref name="cameraPosition"/>, and adds the upload pass when a level changed.
    /// Call between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>.
    /// </summary>
    public SkyVisibilityFrame AddUpload(RenderGraph graph, Vector3 cameraPosition, IReadOnlyList<IChunk> meshedChunks, IReadOnlyCollection<IChunk> loadedChunks)
    {
        _store.Enqueue(meshedChunks);
        foreach (var occupancy in _store.TakeCompleted())
        {
            _clipmap.SetChunk(occupancy);
        }

        _clipmap.Retain(loadedChunks);
        _clipmap.Recenter(cameraPosition);
        var upload = _gpu.Stage(_clipmap) is { } staged ? OccupancyUploadGraphPass.Add(graph, _gpu, staged) : (BufferRef?)null;
        return new SkyVisibilityFrame(_gpu.CreateLighting(_clipmap), upload);
    }

    /// <summary>
    /// Releases the clipmap buffer through the device's release queue.
    /// </summary>
    public void Dispose() => _gpu.Dispose();
}
