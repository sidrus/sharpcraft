using System.Runtime.InteropServices;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Chunks;

/// <summary>
/// Keeps the opaque mesh of every loaded chunk in GPU buffers, remeshing dirty chunks and staging their uploads.
/// </summary>
/// <param name="device">The device that owns the buffers.</param>
/// <param name="meshManager">Meshes dirty chunks in the background.</param>
public sealed class GpuChunkMeshStore(IGpuDevice device, ChunkMeshManager meshManager) : IDisposable
{
    private const long MaxUploadBytesPerFrame = 32L * 1024 * 1024;
    private const int VertexStride = 32;
    private const int UploadAlignment = 16;
    private const BufferUsage VertexUsage = BufferUsage.ShaderResource | BufferUsage.CopyDest;
    private const BufferUsage IndexUsage = BufferUsage.Index | BufferUsage.CopyDest;

    private readonly ChunkResidency<GpuChunkMesh> _residency = new();
    private readonly List<IChunk> _meshed = [];
    private readonly HashSet<IChunk> _awaitingUpload = [];

    /// <summary>
    /// The mesh of every chunk that has GPU data.
    /// </summary>
    public IReadOnlyCollection<GpuChunkMesh> Meshes => _residency.Values;

    /// <summary>
    /// The chunks waiting to be meshed or uploaded.
    /// </summary>
    public int PendingMeshes => meshManager.ProcessingChunksCount + _meshed.Count;

    /// <summary>
    /// Releases the meshes of chunks that are no longer loaded and queues every dirty loaded chunk for meshing.
    /// </summary>
    /// <param name="loadedChunks">The world's loaded chunks.</param>
    public void Update(IReadOnlyCollection<IChunk> loadedChunks)
    {
        var loaded = loadedChunks.ToHashSet();
        foreach (var mesh in _residency.Retain(loaded))
        {
            Release(mesh);
        }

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
            .Select(ReadOpaqueMesh)
            .ToList();
        var count = ChunkUploadBudget.CountFitting(meshes.Select(CalculateUploadSize).ToList(), MaxUploadBytesPerFrame);
        var uploads = new List<ChunkUpload>(count);
        for (var index = 0; index < count; index++)
        {
            var chunk = _meshed[index];
            _awaitingUpload.Remove(chunk);
            var mesh = meshes[index];
            if (mesh.Indices.Length > 0)
            {
                uploads.Add(Upload(chunk, mesh));
            }
            else if (_residency.Remove(chunk) is { } removed)
            {
                Release(removed);
            }
        }

        _meshed.RemoveRange(0, count);
        return uploads;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var mesh in _residency.Retain([]))
        {
            Release(mesh);
        }
    }

    private static IChunkMesh ReadOpaqueMesh(IChunk chunk)
    {
        lock (chunk)
        {
            return chunk.OpaqueMesh;
        }
    }

    private static long CalculateUploadSize(IChunkMesh mesh) =>
        ((long)mesh.Vertices.Length * sizeof(float)) + ((long)mesh.Indices.Length * sizeof(uint));

    private ChunkUpload Upload(IChunk chunk, IChunkMesh mesh)
    {
        var vertexBytes = MemoryMarshal.AsBytes(mesh.Vertices.AsSpan());
        var indexBytes = MemoryMarshal.AsBytes(mesh.Indices.AsSpan());
        var vertexUpload = device.AllocateUpload(vertexBytes.Length, UploadAlignment);
        var indexUpload = device.AllocateUpload(indexBytes.Length, UploadAlignment);
        vertexBytes.CopyTo(vertexUpload.Span);
        indexBytes.CopyTo(indexUpload.Span);

        var vertices = device.CreateBuffer(new BufferDesc(vertexBytes.Length, VertexStride, VertexUsage, MemoryKind.DeviceLocal), $"Chunk {chunk.X},{chunk.Z} vertices");
        var vertexView = device.CreateShaderResourceView(vertices, new BufferViewDesc(BufferViewKind.Raw, 0, vertexBytes.Length));
        var indices = device.CreateBuffer(new BufferDesc(indexBytes.Length, sizeof(uint), IndexUsage, MemoryKind.DeviceLocal), $"Chunk {chunk.X},{chunk.Z} indices");
        var gpuMesh = new GpuChunkMesh(vertices, vertexView, indices, mesh.Indices.Length, chunk.WorldPosition);
        if (_residency.Set(chunk, gpuMesh) is { } replaced)
        {
            Release(replaced);
        }

        return new ChunkUpload(gpuMesh, vertexUpload, indexUpload);
    }

    private void Release(GpuChunkMesh mesh)
    {
        device.Release(mesh.VertexView);
        device.Release(mesh.Vertices);
        device.Release(mesh.Indices);
    }
}
