using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Renders the depth of every frustum-visible opaque chunk mesh at the camera's screen size, without the texels the terrain pass cuts
/// out by albedo alpha, for the screen-space passes that read it.
/// </summary>
public static class DepthPrepassGraphPass
{
    private static readonly GraphicsPipelineKey _pipeline = new(
        "terrain_vs",
        "depth_prepass_ps",
        Format.Unknown,
        CullMode.None,
        BlendMode.Opaque,
        new DepthTest(Format.D32Float, DepthCompare.Greater, true));

    /// <summary>
    /// Adds the "Depth prepass" pass, which clears a new <c>D32Float</c> texture to 0 and draws the visible meshes into it.
    /// </summary>
    /// <returns>The prepass depth.</returns>
    public static TextureRef Add(ScenePass scene, DepthPrepassDraw draw)
    {
        var camera = scene.Context.Camera;
        var visible = ChunkVisibility.SelectVisible(draw.Meshes, camera.ViewProjection);
        var desc = new TextureDesc(camera.ScreenWidth, camera.ScreenHeight, 1, Format.D32Float, TextureUsage.DepthStencil | TextureUsage.ShaderResource);
        var depth = default(TextureRef);
        scene.Graph.AddPass(
            "Depth prepass",
            pass =>
            {
                depth = pass.CreateTexture("Prepass depth", desc);
                foreach (var upload in draw.Uploads)
                {
                    pass.ReadBuffer(upload.Vertices, BarrierSync.VertexShading);
                    pass.ReadIndexBuffer(upload.Indices);
                }

                pass.WriteDepth(depth, LoadOp.Clear);
            },
            context =>
            {
                var commands = context.Commands;
                commands.SetPipeline(scene.Pipelines.Get(_pipeline));
                commands.SetConstantBuffer(scene.FrameConstants);
                foreach (var mesh in visible)
                {
                    commands.PushConstants(new TerrainConstants { ChunkOrigin = mesh.Origin, VertexBufferIndex = mesh.VertexView.Value, AlbedoIndex = draw.Albedo.Value });
                    commands.SetIndexBuffer(mesh.Indices, IndexFormat.UInt32, 0);
                    commands.DrawIndexed(mesh.IndexCount, 1, 0, 0, 0);
                }
            });
        return depth;
    }
}
