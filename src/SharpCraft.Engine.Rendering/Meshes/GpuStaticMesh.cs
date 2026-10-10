using System.Numerics;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Meshes;

/// <summary>
/// A textured pos(3)/uv(2)/normal(3) mesh in GPU memory, drawn once per placement with <c>Passes/StaticMesh.hlsl</c>.
/// Created by <see cref="StaticMeshUploader"/>.
/// </summary>
public sealed class GpuStaticMesh
{
    internal const int FloatsPerVertex = 8;
    internal const int VertexStride = FloatsPerVertex * sizeof(float);

    private readonly IGpuDevice _device;
    private readonly StaticMeshResources _resources;
    private readonly List<Vector3> _placements = [];

    internal GpuStaticMesh(IGpuDevice device, StaticMeshResources resources)
    {
        _device = device;
        _resources = resources;
    }

    /// <summary>
    /// The world positions the mesh is drawn at, in placement order.
    /// </summary>
    public IReadOnlyList<Vector3> Placements => _placements;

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
                VertexBufferIndex = _resources.VertexView.Value,
                TextureIndex = _resources.Texture.View.Value
            });
            commands.Draw(_resources.VertexCount, 1, 0, 0);
        }
    }

    /// <summary>
    /// Releases the vertex buffer, its view, the texture, and its view through the device's release queue.
    /// </summary>
    public void Release()
    {
        _device.Release(_resources.VertexView);
        _device.Release(_resources.Vertices);
        _device.Release(_resources.Texture.View);
        _device.Release(_resources.Texture.Texture);
    }
}
