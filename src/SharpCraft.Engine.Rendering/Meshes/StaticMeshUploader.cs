using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Meshes;

/// <summary>
/// Uploads CPU static meshes into GPU vertex buffers and textures through the frame's upload ring.
/// </summary>
/// <param name="device">The device that owns the buffers, the textures, and the upload ring.</param>
public sealed class StaticMeshUploader(IGpuDevice device)
{
    private const int UploadAlignment = 16;
    private const BufferUsage VertexUsage = BufferUsage.ShaderResource | BufferUsage.CopyDest;

    /// <summary>
    /// Records the upload of the vertices and the texture into a frame's command list and leaves both readable by the
    /// mesh's shaders. The texture is <see cref="Format.Rgba8Unorm"/> and the shader samples it with
    /// <see cref="SamplerSlot.PointClamp"/>. Call between <see cref="IGpuDevice.BeginFrame"/> and
    /// <see cref="IGpuDevice.EndFrame"/>, outside a rendering scope.
    /// </summary>
    /// <param name="commands">The frame's command list.</param>
    /// <param name="mesh">The mesh to upload.</param>
    /// <returns>The mesh, with no placements.</returns>
    public GpuStaticMesh Upload(ICommandList commands, StaticMeshData mesh)
    {
        var vertexBytes = MemoryMarshal.AsBytes(mesh.Vertices.AsSpan());
        var upload = device.AllocateUpload(vertexBytes.Length, UploadAlignment);
        vertexBytes.CopyTo(upload.Span);

        var buffer = device.CreateBuffer(
            new BufferDesc(vertexBytes.Length, GpuStaticMesh.VertexStride, VertexUsage, MemoryKind.DeviceLocal),
            mesh.Name);
        var view = device.CreateShaderResourceView(buffer, new BufferViewDesc(BufferViewKind.Raw, 0, vertexBytes.Length));
        commands.CopyBuffer(upload.Buffer, upload.Offset, buffer, 0, upload.Size);
        commands.Barrier(
            [],
            [new BufferBarrier(buffer, BarrierSync.Copy, BarrierSync.VertexShading, BarrierAccess.CopyDest, BarrierAccess.ShaderResource)],
            []);

        var texture = new TextureUploader(device).Upload(commands, mesh.Texture);
        return new GpuStaticMesh(device, new StaticMeshResources(buffer, view, mesh.Vertices.Length / GpuStaticMesh.FloatsPerVertex, texture));
    }
}
