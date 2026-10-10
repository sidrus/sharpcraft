using SharpCraft.Engine.Rendering.Shadows;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the shadow passes draw and where.
/// </summary>
/// <param name="Map">The cascade texture array the passes render into.</param>
/// <param name="Cascades">The reversed-depth cascades from <see cref="ShadowCascades.ComputeReversedDepth"/>, one pass each.</param>
/// <param name="Meshes">Every resident opaque chunk mesh, all of which cast into every cascade.</param>
/// <param name="Uploads">The buffers this frame's upload pass writes, which the passes wait on.</param>
public sealed record ShadowDraw(
    ShadowMap Map,
    ShadowCascades.Result Cascades,
    IReadOnlyCollection<GpuChunkMesh> Meshes,
    IReadOnlyList<ChunkUploadBuffers> Uploads);
