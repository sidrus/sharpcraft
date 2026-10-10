using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Copies the opaque scene color into a transient texture that a later pass samples while it draws into the scene color.
/// </summary>
public static class OpaqueSnapshotGraphPass
{
    private static readonly GraphicsPipelineKey _pipeline = new("fullscreen_vs", "copy_ps", Format.Rgba16Float, CullMode.None, BlendMode.Opaque, null);

    /// <summary>
    /// Adds the "Opaque snapshot" pass, which writes every texel of a new <c>Rgba16Float</c> texture at the camera's screen size.
    /// </summary>
    /// <returns>The snapshot.</returns>
    public static TextureRef Add(ScenePass scene, TextureRef sceneColor)
    {
        var camera = scene.Context.Camera;
        var desc = new TextureDesc(camera.ScreenWidth, camera.ScreenHeight, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.ShaderResource);
        var snapshot = default(TextureRef);
        scene.Graph.AddPass(
            "Opaque snapshot",
            pass =>
            {
                snapshot = pass.CreateTexture("Opaque snapshot", desc);
                pass.ReadTexture(sceneColor);
                pass.WriteColor(snapshot, LoadOp.DontCare);
            },
            context =>
            {
                context.Commands.SetPipeline(scene.Pipelines.Get(_pipeline));
                context.Commands.PushConstants(new CopyConstants { SourceIndex = context.ResolveBindless(sceneColor).Value });
                context.Commands.Draw(3, 1, 0, 0);
            });
        return snapshot;
    }
}
