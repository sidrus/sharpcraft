using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Adds the RHI scene to a frame's render graph: chunk uploads, sky, terrain, sun, and the output transform.
/// </summary>
/// <param name="device">The device the frame constants are allocated on.</param>
/// <param name="pipelines">The pipeline cache the passes draw with.</param>
/// <param name="chunks">The chunk meshes, updated and uploaded every frame.</param>
public sealed class SceneRenderer(IGpuDevice device, PipelineLibrary pipelines, GpuChunkMeshStore chunks)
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
        chunks.Update(frame.LoadedChunks);
        var uploads = chunks.PrepareUploads();
        var scene = new ScenePass(graph, pipelines, FrameConstantsUpload.Write(device, frame.Context, new FrameLighting(null, null, null)), frame.Context);
        var uploaded = ChunkUploadGraphPass.Add(graph, uploads);
        var targets = SkyGraphPass.Add(scene);
        TerrainGraphPass.Add(scene, new TerrainDraw(targets, frame.Materials, [.. chunks.Meshes], uploaded));
        SunGraphPass.Add(scene, targets);
        OutputGraphPass.Add(scene, new OutputDraw(targets.Color, output, outputFormat));
    }
}
