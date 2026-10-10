using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Adds the RHI scene to a frame's render graph: chunk uploads, light clusters, sky, terrain, sun, and the output transform.
/// </summary>
/// <param name="device">The device the frame constants are allocated on.</param>
/// <param name="pipelines">The pipeline cache the passes draw with.</param>
/// <param name="chunks">The chunk meshes, updated and uploaded every frame.</param>
/// <param name="clusters">The per-cluster light lists, culled every frame.</param>
public sealed class SceneRenderer(IGpuDevice device, PipelineLibrary pipelines, GpuChunkMeshStore chunks, LightClusters clusters)
{
    /// <summary>
    /// Updates the chunk meshes and adds the scene passes, which leave the tone-mapped scene in <paramref name="output"/>.
    /// Call between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>.
    /// </summary>
    /// <param name="graph">The frame's render graph.</param>
    /// <param name="frame">What the frame draws.</param>
    /// <param name="output">The display target, imported by the caller, with the camera's screen size.</param>
    /// <param name="outputFormat">The display target's format.</param>
    public void AddPasses(RenderGraph graph, SceneFrame frame, TextureRef output, Format outputFormat)
    {
        var context = frame.Context;
        chunks.Update(frame.LoadedChunks);
        var uploaded = ChunkUploadGraphPass.Add(graph, chunks.PrepareUploads());
        var clusterViews = clusters.AddPass(graph, new LightClusterFrame(context.Camera.View, context.Camera.Projection, context.Lighting.PointLights ?? []));
        var frameConstants = FrameConstantsUpload.Write(device, context, new FrameLighting(null, null, clusterViews));
        var scene = new ScenePass(graph, pipelines, frameConstants, context);
        var targets = SkyGraphPass.Add(scene);
        TerrainGraphPass.Add(scene, new TerrainDraw(targets, frame.Materials, [.. chunks.Meshes], uploaded));
        SunGraphPass.Add(scene, targets);
        OutputGraphPass.Add(scene, new OutputDraw(targets.Color, output, outputFormat));
    }
}
