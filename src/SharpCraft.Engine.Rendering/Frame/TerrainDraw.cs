using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Meshes;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the terrain pass draws and where.
/// </summary>
/// <param name="Targets">The scene color and depth.</param>
/// <param name="Materials">The block texture array views.</param>
/// <param name="Meshes">Every resident chunk mesh, culled against the frustum by the pass.</param>
/// <param name="Uploads">The buffers this frame's upload pass writes, which the pass waits on.</param>
/// <param name="Clusters">The frame's clustered light lists, which the pass reads in pixel shading.</param>
/// <param name="ShadowMap">The sun's cascade texture array, which the pass samples in pixel shading, or null when the frame has no shadow map.</param>
/// <param name="StaticMeshes">The static meshes drawn after the chunks with the static mesh pipeline.</param>
/// <param name="AmbientOcclusion">The screen-space ambient occlusion the ambient term multiplies by, or null when the frame has none.</param>
/// <param name="ContactShadows">The screen-space sun visibility the chunks' sun light multiplies by, or null when the frame has none.</param>
/// <param name="Occupancy">The clipmap buffer this frame's occupancy upload writes, or null in a frame without an upload.</param>
public sealed record TerrainDraw(
    SceneTargets Targets,
    TerrainMaterials Materials,
    IReadOnlyCollection<GpuChunkMesh> Meshes,
    IReadOnlyList<ChunkUploadBuffers> Uploads,
    ClusterLightViews Clusters,
    TextureRef? ShadowMap,
    IReadOnlyList<GpuStaticMesh> StaticMeshes,
    TextureRef? AmbientOcclusion,
    TextureRef? ContactShadows,
    BufferRef? Occupancy);
