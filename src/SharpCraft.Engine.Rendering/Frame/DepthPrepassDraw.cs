using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the depth prepass draws.
/// </summary>
/// <param name="Meshes">Every resident opaque chunk mesh, culled against the frustum by the pass.</param>
/// <param name="Uploads">The buffers this frame's upload pass writes, which the pass waits on.</param>
/// <param name="Albedo">The sampled view of the block atlas albedo layer, whose alpha cuts texels out of the depth.</param>
public sealed record DepthPrepassDraw(IReadOnlyCollection<GpuChunkMesh> Meshes, IReadOnlyList<ChunkUploadBuffers> Uploads, BindlessIndex Albedo);
