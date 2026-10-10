using System.Runtime.InteropServices;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Chunks;

/// <summary>
/// Keeps one kind of chunk mesh in GPU buffers, creating and releasing the buffers as chunks are remeshed and unloaded.
/// </summary>
/// <param name="device">The device that owns the buffers.</param>
/// <param name="namePrefix">Inserted before "vertices" and "indices" in the buffers' debug names.</param>
internal sealed class GpuChunkMeshResidency(IGpuDevice device, string namePrefix)
{
    private const int VertexStride = 32;
    private const int UploadAlignment = 16;
    private const BufferUsage VertexUsage = BufferUsage.ShaderResource | BufferUsage.CopyDest;
    private const BufferUsage IndexUsage = BufferUsage.Index | BufferUsage.CopyDest;

    private readonly ChunkResidency<GpuChunkMesh> _residency = new();

    /// <summary>
    /// The mesh of every chunk that has GPU data of this kind.
    /// </summary>
    public IReadOnlyCollection<GpuChunkMesh> Values => _residency.Values;

    /// <summary>
    /// Replaces the chunk's mesh, releasing the previous one, or removes it when <paramref name="mesh"/> is empty.
    /// </summary>
    /// <param name="chunk">The chunk.</param>
    /// <param name="mesh">The chunk's new mesh.</param>
    /// <returns>The staged copy into the new buffers, or <see langword="null"/> when the mesh is empty.</returns>
    public ChunkUpload? Store(IChunk chunk, IChunkMesh mesh)
    {
        if (mesh.Indices.Length == 0)
        {
            if (_residency.Remove(chunk) is { } removed)
            {
                Release(removed);
            }

            return null;
        }

        var vertexBytes = MemoryMarshal.AsBytes(mesh.Vertices.AsSpan());
        var indexBytes = MemoryMarshal.AsBytes(mesh.Indices.AsSpan());
        var vertexUpload = device.AllocateUpload(vertexBytes.Length, UploadAlignment);
        var indexUpload = device.AllocateUpload(indexBytes.Length, UploadAlignment);
        vertexBytes.CopyTo(vertexUpload.Span);
        indexBytes.CopyTo(indexUpload.Span);

        var vertices = device.CreateBuffer(new BufferDesc(vertexBytes.Length, VertexStride, VertexUsage, MemoryKind.DeviceLocal), $"Chunk {chunk.X},{chunk.Z} {namePrefix}vertices");
        var vertexView = device.CreateShaderResourceView(vertices, new BufferViewDesc(BufferViewKind.Raw, 0, vertexBytes.Length));
        var indices = device.CreateBuffer(new BufferDesc(indexBytes.Length, sizeof(uint), IndexUsage, MemoryKind.DeviceLocal), $"Chunk {chunk.X},{chunk.Z} {namePrefix}indices");
        var gpuMesh = new GpuChunkMesh(vertices, vertexView, indices, mesh.Indices.Length, chunk.WorldPosition);
        if (_residency.Set(chunk, gpuMesh) is { } replaced)
        {
            Release(replaced);
        }

        return new ChunkUpload(gpuMesh, vertexUpload, indexUpload);
    }

    /// <summary>
    /// Releases the mesh of every chunk that is not loaded.
    /// </summary>
    /// <param name="loadedChunks">The chunks whose meshes stay resident.</param>
    public void Retain(IEnumerable<IChunk> loadedChunks)
    {
        foreach (var mesh in _residency.Retain(loadedChunks))
        {
            Release(mesh);
        }
    }

    private void Release(GpuChunkMesh mesh)
    {
        device.Release(mesh.VertexView);
        device.Release(mesh.Vertices);
        device.Release(mesh.Indices);
    }
}
