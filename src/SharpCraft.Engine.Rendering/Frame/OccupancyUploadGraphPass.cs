using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.SkyVisibility;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The frame-start pass that copies the staged occupancy clipmap levels into the clipmap buffer before any pass reads it.
/// </summary>
public static class OccupancyUploadGraphPass
{
    private static readonly BufferAccess _shadingRead = new(BarrierSync.PixelShading, BarrierAccess.ShaderResource);

    /// <summary>
    /// Imports the clipmap buffer in the pixel shader read state it starts and ends every frame in, declares it as a copy
    /// destination, and records the upload.
    /// </summary>
    /// <returns>The graph reference of the clipmap buffer, for the passes that read it.</returns>
    public static BufferRef Add(RenderGraph graph, GpuOccupancyClipmap clipmap, OccupancyUpload upload)
    {
        var buffer = graph.ImportBuffer("Occupancy clipmap", clipmap.Buffer, clipmap.Desc, _shadingRead, _shadingRead);
        graph.AddPass(
            "Occupancy upload",
            pass => pass.CopyDest(buffer),
            context => upload.Record(context.Commands));
        return buffer;
    }
}
