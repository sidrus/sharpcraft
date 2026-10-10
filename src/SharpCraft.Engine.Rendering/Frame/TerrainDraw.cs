namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the terrain pass draws and where.
/// </summary>
/// <param name="Targets">The scene color and depth.</param>
/// <param name="Materials">The block atlas views.</param>
/// <param name="Meshes">Every resident chunk mesh, culled against the frustum by the pass.</param>
/// <param name="Uploads">The buffers this frame's upload pass writes, which the pass waits on.</param>
public sealed record TerrainDraw(
    SceneTargets Targets,
    TerrainMaterials Materials,
    IReadOnlyCollection<GpuChunkMesh> Meshes,
    IReadOnlyList<ChunkUploadBuffers> Uploads);
