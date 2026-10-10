using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The frame-start pass that copies newly staged chunk meshes into their buffers before any pass reads them.
/// </summary>
public static class ChunkUploadGraphPass
{
    private const int VertexStride = 32;
    private const BufferUsage VertexUsage = BufferUsage.ShaderResource | BufferUsage.CopyDest;
    private const BufferUsage IndexUsage = BufferUsage.Index | BufferUsage.CopyDest;

    private static readonly BufferAccess _untouched = new(BarrierSync.None, BarrierAccess.NoAccess);

    /// <summary>
    /// Imports every uploaded buffer, declares it as a copy destination, and records the uploads.
    /// </summary>
    /// <returns>The graph references of each upload's buffers, for the passes that read them.</returns>
    public static IReadOnlyList<ChunkUploadBuffers> Add(RenderGraph graph, IReadOnlyList<ChunkUpload> uploads)
    {
        var buffers = uploads
            .Select(upload => new ChunkUploadBuffers(
                graph.ImportBuffer(
                    "Chunk vertices",
                    upload.Mesh.Vertices,
                    new BufferDesc(upload.Vertices.Size, VertexStride, VertexUsage, MemoryKind.DeviceLocal),
                    _untouched,
                    null),
                graph.ImportBuffer(
                    "Chunk indices",
                    upload.Mesh.Indices,
                    new BufferDesc(upload.IndexData.Size, sizeof(uint), IndexUsage, MemoryKind.DeviceLocal),
                    _untouched,
                    null)))
            .ToList();
        graph.AddPass(
            "Chunk upload",
            pass =>
            {
                foreach (var upload in buffers)
                {
                    pass.CopyDest(upload.Vertices);
                    pass.CopyDest(upload.Indices);
                }
            },
            context =>
            {
                foreach (var upload in uploads)
                {
                    upload.Record(context.Commands);
                }
            });
        return buffers;
    }
}
