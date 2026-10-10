using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Marches a short screen-space ray from every pixel toward the sun into a one-channel texture of sun visibility.
/// </summary>
public static class ContactShadowGraphPass
{
    private const int JitterFrames = 8;
    private const uint StepCount = 16;
    private const float RayLength = 0.4f;
    private const float Thickness = 0.1f;

    private static readonly GraphicsPipelineKey _pipeline = new("fullscreen_vs", "contact_shadows_ps", Format.R16Float, CullMode.None, BlendMode.Opaque, null);

    /// <summary>
    /// Adds the "Contact shadows" pass, which writes every texel of a new <c>R16Float</c> texture at the camera's screen size.
    /// </summary>
    /// <returns>The contact shadows, 0 where a nearby surface blocks the sun and 1 elsewhere.</returns>
    public static TextureRef Add(ScenePass scene, ContactShadowDraw draw)
    {
        var camera = scene.Context.Camera;
        var desc = new TextureDesc(camera.ScreenWidth, camera.ScreenHeight, 1, Format.R16Float, TextureUsage.RenderTarget | TextureUsage.ShaderResource);
        var constants = new ContactShadowConstants
        {
            StepCount = StepCount,
            RayLength = RayLength,
            Thickness = Thickness,
            FrameJitter = (float)(draw.FrameIndex % JitterFrames) / JitterFrames
        };
        var shadows = default(TextureRef);
        scene.Graph.AddPass(
            "Contact shadows",
            pass =>
            {
                shadows = pass.CreateTexture("Contact shadows", desc);
                pass.ReadTexture(draw.Depth);
                pass.WriteColor(shadows, LoadOp.DontCare);
            },
            passContext =>
            {
                var commands = passContext.Commands;
                commands.SetPipeline(scene.Pipelines.Get(_pipeline));
                commands.SetConstantBuffer(scene.FrameConstants);
                commands.PushConstants(constants with { DepthIndex = passContext.ResolveBindless(draw.Depth).Value });
                commands.Draw(3, 1, 0, 0);
            });
        return shadows;
    }
}
