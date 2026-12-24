using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.ScreenSpace;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the water pass draws and reads.
/// </summary>
/// <param name="Targets">The scene color it blends into and the opaque depth it tests and samples, which needs <c>ShaderResource</c> usage.</param>
/// <param name="Meshes">Every resident water mesh, culled against the frustum by the pass.</param>
/// <param name="Uploads">The buffers this frame's upload pass writes, which the pass waits on.</param>
/// <param name="Clusters">The frame's per-cluster light lists.</param>
/// <param name="ShadowMap">The cascade array the frame constants index, or null when the frame has no shadow map.</param>
/// <param name="AerialPerspective">The aerial perspective atlas the water applies to its own color, or null for none.</param>
/// <param name="Occupancy">The clipmap buffer this frame's occupancy upload writes, or null in a frame without an upload.</param>
/// <param name="HiZ">The persistent pyramid the pass builds from the opaque depth for screen-space reflections.</param>
public sealed record WaterDraw(
    SceneTargets Targets,
    IReadOnlyCollection<GpuChunkMesh> Meshes,
    IReadOnlyList<ChunkUploadBuffers> Uploads,
    ClusterLightViews Clusters,
    TextureRef? ShadowMap,
    TextureRef? AerialPerspective,
    BufferRef? Occupancy,
    HiZBuffer HiZ);
