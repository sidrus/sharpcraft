using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.IBL;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Adds the image-based lighting bake, chunk uploads, light clusters, shadow cascades, sky, terrain with the static meshes,
/// sun, water, and output transform to a frame's render graph.
/// </summary>
/// <param name="device">The device the frame constants are allocated on.</param>
/// <param name="pipelines">The pipeline cache the passes draw with.</param>
/// <param name="chunks">The chunk meshes, updated and uploaded every frame.</param>
/// <param name="clusters">The per-cluster light lists, culled every frame.</param>
/// <param name="environment">The image-based lighting maps, rebaked whenever the sun moves.</param>
/// <param name="shadowMap">The sun's cascade array, redrawn every frame the sun gives light.</param>
public sealed class SceneRenderer(
    IGpuDevice device,
    PipelineLibrary pipelines,
    GpuChunkMeshStore chunks,
    LightClusters clusters,
    EnvironmentLighting environment,
    ShadowMap shadowMap)
{
    private readonly IblMaps _ibl = new(environment.Irradiance, environment.Prefilter, environment.Dfg, EnvironmentLighting.PrefilterMipCount);

    /// <summary>
    /// Updates the chunk meshes and adds the scene passes, which leave the tone-mapped scene in <paramref name="output"/>.
    /// Call between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>.
    /// </summary>
    /// <param name="graph">The frame's render graph.</param>
    /// <param name="frame">What the frame draws.</param>
    /// <param name="output">The display target, imported by the caller, with the camera's screen size.</param>
    /// <param name="outputFormat">The display target's format.</param>
    /// <returns>The scene color and depth, which passes the caller adds afterward can read.</returns>
    public SceneTargets AddPasses(RenderGraph graph, SceneFrame frame, TextureRef output, Format outputFormat)
    {
        var context = frame.Context;
        AddIblBake(graph, IblBakeInputs.FromContext(context));
        chunks.Update(frame.LoadedChunks);
        var uploaded = ChunkUploadGraphPass.Add(graph, chunks.PrepareUploads());
        GpuChunkMesh[] meshes = [.. chunks.Meshes];
        var clusterViews = clusters.AddPass(graph, new LightClusterFrame(context.Camera.View, context.Camera.Projection, context.Lighting.PointLights ?? []));
        var shadows = SunShadowCascades.Compute(context) is { } cascades ? new ShadowLighting(cascades, shadowMap.View) : null;
        var frameConstants = FrameConstantsUpload.Write(device, FrameConstantsUpload.Create(context, new FrameLighting(shadows, _ibl, clusterViews), context.Camera.ViewProjection));
        var scene = new ScenePass(graph, pipelines, frameConstants, context);
        TextureRef? shadowRef = shadows is null ? null : ShadowGraphPass.Add(scene, new ShadowDraw(shadowMap, shadows.Cascades, meshes, uploaded));
        var targets = SkyGraphPass.Add(scene);
        TerrainGraphPass.Add(scene, new TerrainDraw(targets, frame.Materials, meshes, uploaded, clusterViews, shadowRef, frame.StaticMeshes));
        SunGraphPass.Add(scene, targets);
        WaterGraphPass.Add(scene, new WaterDraw(targets, [.. chunks.WaterMeshes], uploaded, clusterViews, shadowRef));
        OutputGraphPass.Add(scene, new OutputDraw(targets.Color, output, outputFormat));
        return targets;
    }

    private void AddIblBake(RenderGraph graph, IblBakeInputs inputs) =>
        graph.AddPass("IBL bake", pass => pass.MarkSideEffects(), context => environment.Record(context.Commands, inputs));
}
