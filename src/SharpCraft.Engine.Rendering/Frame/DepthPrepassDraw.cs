using SharpCraft.Engine.Rendering.Meshes;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the depth prepass draws.
/// </summary>
/// <param name="Meshes">Every resident opaque chunk mesh, culled against the frustum by the pass.</param>
/// <param name="Uploads">The buffers this frame's upload pass writes, which the pass waits on.</param>
/// <param name="Materials">The block texture array views, whose albedo alpha cuts texels out and whose normal and specular maps give the normal and roughness.</param>
/// <param name="StaticMeshes">The static meshes the terrain pass draws.</param>
public sealed record DepthPrepassDraw(
    IReadOnlyCollection<GpuChunkMesh> Meshes,
    IReadOnlyList<ChunkUploadBuffers> Uploads,
    TerrainMaterials Materials,
    IReadOnlyList<GpuStaticMesh> StaticMeshes);
