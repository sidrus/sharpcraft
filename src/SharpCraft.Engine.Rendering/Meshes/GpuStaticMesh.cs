using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Meshes;

/// <summary>
/// A textured pos(3)/uv(2)/normal(3) mesh in GPU memory, drawn once per placement with <c>Passes/StaticMesh.hlsl</c>.
/// </summary>
public sealed class GpuStaticMesh
{
    private const int FloatsPerVertex = 8;
    private const int VertexStride = FloatsPerVertex * sizeof(float);
    private const int UploadAlignment = 16;
    private const BufferUsage VertexUsage = BufferUsage.ShaderResource | BufferUsage.CopyDest;

    private readonly IGpuDevice _device;
    private readonly BufferHandle _vertices;
    private readonly BindlessIndex _vertexView;
    private readonly int _vertexCount;
    private readonly UploadedTexture _texture;
    private readonly List<Vector3> _placements = [];

    private GpuStaticMesh(IGpuDevice device, BufferHandle vertices, BindlessIndex vertexView, int vertexCount, UploadedTexture texture)
    {
        _device = device;
        _vertices = vertices;
        _vertexView = vertexView;
        _vertexCount = vertexCount;
        _texture = texture;
    }

    /// <summary>
    /// The world positions the mesh is drawn at, in placement order.
    /// </summary>
    public IReadOnlyList<Vector3> Placements => _placements;

    /// <summary>
    /// Records the upload of the vertices and the texture into a frame's command list and leaves both readable by the
    /// mesh's shaders. The texture is <see cref="Format.Rgba8Unorm"/> and the shader samples it with
    /// <see cref="SamplerSlot.PointClamp"/>. Call between <see cref="IGpuDevice.BeginFrame"/> and
    /// <see cref="IGpuDevice.EndFrame"/>, outside a rendering scope.
    /// </summary>
    /// <param name="commands">The frame's command list.</param>
    /// <param name="device">The device that owns the buffer and the texture.</param>
    /// <param name="vertices">The triangle list, eight floats per vertex.</param>
    /// <param name="texture">The base color texture, whose first row is sampled at v = 0.</param>
    /// <param name="debugName">The name of the vertex buffer shown by GPU debuggers.</param>
    /// <returns>The mesh, with no placements.</returns>
    public static GpuStaticMesh Upload(ICommandList commands, IGpuDevice device, float[] vertices, RgbaImage texture, string debugName)
    {
        var vertexBytes = MemoryMarshal.AsBytes(vertices.AsSpan());
        var upload = device.AllocateUpload(vertexBytes.Length, UploadAlignment);
        vertexBytes.CopyTo(upload.Span);

        var buffer = device.CreateBuffer(new BufferDesc(vertexBytes.Length, VertexStride, VertexUsage, MemoryKind.DeviceLocal), debugName);
        var view = device.CreateShaderResourceView(buffer, new BufferViewDesc(BufferViewKind.Raw, 0, vertexBytes.Length));
        commands.CopyBuffer(upload.Buffer, upload.Offset, buffer, 0, upload.Size);
        commands.Barrier(
            [],
            [new BufferBarrier(buffer, BarrierSync.Copy, BarrierSync.VertexShading, BarrierAccess.CopyDest, BarrierAccess.ShaderResource)],
            []);

        var uploaded = new TextureUploader(device).Upload(commands, texture);
        return new GpuStaticMesh(device, buffer, view, vertices.Length / FloatsPerVertex, uploaded);
    }

    /// <summary>
    /// Adds a placement. Call on the render thread.
    /// </summary>
    /// <param name="position">The world position added to every vertex.</param>
    public void Place(Vector3 position) => _placements.Add(position);

    /// <summary>
    /// Pushes <see cref="StaticMeshConstants"/> and draws the mesh once per placement. The caller binds the pipeline and
    /// the frame constants first.
    /// </summary>
    /// <param name="commands">The frame's command list, inside a rendering scope.</param>
    public void Record(ICommandList commands)
    {
        foreach (var placement in _placements)
        {
            commands.PushConstants(new StaticMeshConstants
            {
                Position = placement,
                VertexBufferIndex = _vertexView.Value,
                TextureIndex = _texture.View.Value
            });
            commands.Draw(_vertexCount, 1, 0, 0);
        }
    }

    /// <summary>
    /// Releases the vertex buffer, its view, the texture, and its view through the device's release queue.
    /// </summary>
    public void Release()
    {
        _device.Release(_vertexView);
        _device.Release(_vertices);
        _device.Release(_texture.View);
        _device.Release(_texture.Texture);
    }
}
