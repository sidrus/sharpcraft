using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Chunks;

/// <summary>
/// Keeps the opaque and water meshes of every loaded chunk in GPU buffers, remeshing dirty chunks and staging their uploads.
/// </summary>
/// <param name="device">The device that owns the buffers.</param>
/// <param name="meshManager">Meshes dirty chunks in the background.</param>
public sealed class GpuChunkMeshStore(IGpuDevice device, ChunkMeshManager meshManager) : IDisposable
{
    private const long MaxUploadBytesPerFrame = 32L * 1024 * 1024;
    private const string WaterNamePrefix = "water ";

    private readonly GpuChunkMeshResidency _opaque = new(device, string.Empty);
    private readonly GpuChunkMeshResidency _water = new(device, WaterNamePrefix);
    private readonly List<IChunk> _meshed = [];
    private readonly HashSet<IChunk> _awaitingUpload = [];

    /// <summary>
    /// The opaque mesh of every chunk that has opaque GPU data.
    /// </summary>
    public IReadOnlyCollection<GpuChunkMesh> Meshes => _opaque.Values;

    /// <summary>
    /// The water mesh of every chunk that has water GPU data.
    /// </summary>
    public IReadOnlyCollection<GpuChunkMesh> WaterMeshes => _water.Values;

    /// <summary>
    /// The chunks waiting to be meshed or uploaded.
    /// </summary>
    public int PendingMeshes => meshManager.ProcessingChunksCount + _meshed.Count;

    /// <summary>
    /// The chunks whose completed meshes the latest <see cref="PrepareUploads"/> call took into the store, in the order it took them.
    /// </summary>
    public IReadOnlyList<IChunk> MeshedChunks { get; private set; } = [];

    /// <summary>
    /// Releases the meshes of chunks that are no longer loaded and queues every dirty loaded chunk for meshing.
    /// </summary>
    /// <param name="loadedChunks">The world's loaded chunks.</param>
    public void Update(IReadOnlyCollection<IChunk> loadedChunks)
    {
        var loaded = loadedChunks.ToHashSet();
        _opaque.Retain(loaded);
        _water.Retain(loaded);
        _meshed.RemoveAll(chunk => !loaded.Contains(chunk));
        _awaitingUpload.IntersectWith(loaded);
        foreach (var chunk in loadedChunks.Where(chunk => chunk.IsDirty))
        {
            meshManager.Enqueue(chunk);
        }
    }

    /// <summary>
    /// Creates buffers for newly meshed chunks and stages their data in the upload ring, up to 32 MB per frame.
    /// Must be called between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>.
    /// </summary>
    /// <returns>The copies the frame must record before any pass reads the meshes.</returns>
    public IReadOnlyList<ChunkUpload> PrepareUploads()
    {
        meshManager.Process();
        while (meshManager.TryGetCompleted(out var completed))
        {
            if (completed is not null && _awaitingUpload.Add(completed))
            {
                _meshed.Add(completed);
            }
        }

        var meshes = _meshed
            .Select(ReadMeshes)
            .ToList();
        var sizes = meshes
            .Select(mesh => CalculateUploadSize(mesh.Opaque) + CalculateUploadSize(mesh.Water))
            .ToList();
        var count = ChunkUploadBudget.CountFitting(sizes, MaxUploadBytesPerFrame);
        var uploads = new List<ChunkUpload>(count * 2);
        for (var index = 0; index < count; index++)
        {
            var chunk = _meshed[index];
            _awaitingUpload.Remove(chunk);
            if (_opaque.Store(chunk, meshes[index].Opaque) is { } opaque)
            {
                uploads.Add(opaque);
            }

            if (_water.Store(chunk, meshes[index].Water) is { } water)
            {
                uploads.Add(water);
            }
        }

        MeshedChunks = _meshed.GetRange(0, count);
        _meshed.RemoveRange(0, count);
        return uploads;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _opaque.Retain([]);
        _water.Retain([]);
    }

    private static (IChunkMesh Opaque, IChunkMesh Water) ReadMeshes(IChunk chunk)
    {
        lock (chunk)
        {
            return (chunk.OpaqueMesh, chunk.TransparentMesh);
        }
    }

    private static long CalculateUploadSize(IChunkMesh mesh) =>
        ((long)mesh.Vertices.Length * sizeof(float)) + ((long)mesh.Indices.Length * sizeof(uint));
}
