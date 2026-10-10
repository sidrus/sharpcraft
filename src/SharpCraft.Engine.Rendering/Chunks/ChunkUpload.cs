using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Chunks;

/// <summary>
/// A chunk mesh's data staged in the upload ring, waiting to be copied into its buffers.
/// </summary>
/// <param name="Mesh">The mesh whose buffers receive the data.</param>
/// <param name="Vertices">The staged vertex bytes.</param>
/// <param name="IndexData">The staged index bytes.</param>
public sealed record ChunkUpload(GpuChunkMesh Mesh, UploadAllocation Vertices, UploadAllocation IndexData)
{
    /// <summary>
    /// Records the copies from the upload ring into the mesh's vertex and index buffers.
    /// </summary>
    /// <param name="commands">The frame's command list.</param>
    public void Record(ICommandList commands)
    {
        commands.CopyBuffer(Vertices.Buffer, Vertices.Offset, Mesh.Vertices, 0, Vertices.Size);
        commands.CopyBuffer(IndexData.Buffer, IndexData.Offset, Mesh.Indices, 0, IndexData.Size);
    }
}
