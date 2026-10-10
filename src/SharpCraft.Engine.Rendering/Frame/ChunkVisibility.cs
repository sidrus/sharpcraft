using System.Numerics;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Selects the chunk meshes whose chunk bounds intersect the camera frustum.
/// </summary>
public static class ChunkVisibility
{
    private static readonly Vector3 _chunkExtent = new(16, 256, 16);

    /// <summary>
    /// Returns the meshes whose 16 by 256 by 16 chunk box intersects the frustum of <paramref name="viewProjection"/>, in input order.
    /// </summary>
    public static IReadOnlyList<GpuChunkMesh> SelectVisible(IEnumerable<GpuChunkMesh> meshes, Matrix4x4 viewProjection)
    {
        var frustum = new Frustum();
        frustum.Update(viewProjection);
        return meshes
            .Where(mesh => frustum.IsBoxInFrustum(mesh.Origin, mesh.Origin + _chunkExtent))
            .ToList();
    }
}
