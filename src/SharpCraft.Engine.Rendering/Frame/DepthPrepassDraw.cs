using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the depth prepass draws.
/// </summary>
/// <param name="Meshes">Every resident opaque chunk mesh, culled against the frustum by the pass.</param>
/// <param name="Uploads">The buffers this frame's upload pass writes, which the pass waits on.</param>
/// <param name="ViewConstants">A <see cref="ShadowViewConstants"/> allocation holding the camera's view-projection, bound at <c>b1</c>.</param>
public sealed record DepthPrepassDraw(
    IReadOnlyCollection<GpuChunkMesh> Meshes,
    IReadOnlyList<ChunkUploadBuffers> Uploads,
    UploadAllocation ViewConstants);
