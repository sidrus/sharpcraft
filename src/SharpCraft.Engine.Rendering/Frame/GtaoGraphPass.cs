using System.Numerics;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Computes screen-space ambient occlusion from the prepass depth into a one-channel texture that the ambient term multiplies by.
/// </summary>
public static class GtaoGraphPass
{
    private const int JitterFrames = 8;

    private static readonly GraphicsPipelineKey _pipeline = new("fullscreen_vs", "gtao_ps", Format.R16Float, CullMode.None, BlendMode.Opaque, null);

    /// <summary>
    /// Adds the "GTAO" pass, which writes every texel of a new <c>R16Float</c> texture at the camera's screen size.
    /// </summary>
    /// <returns>The ambient occlusion, 1 where nothing occludes.</returns>
    public static TextureRef Add(ScenePass scene, GtaoDraw draw)
    {
        var context = scene.Context;
        var camera = context.Camera;
        var desc = new TextureDesc(camera.ScreenWidth, camera.ScreenHeight, 1, Format.R16Float, TextureUsage.RenderTarget | TextureUsage.ShaderResource);
        var constants = new GtaoConstants
        {
            Radius = context.Effects.SsaoRadius,
            Intensity = context.Effects.SsaoIntensity,
            FrameJitter = (float)(draw.FrameIndex % JitterFrames) / JitterFrames,
            ProjectionScale = new Vector2(camera.Projection.M11, camera.Projection.M22),
            TexelSize = Vector2.One / new Vector2(camera.ScreenWidth, camera.ScreenHeight)
        };
        var occlusion = default(TextureRef);
        scene.Graph.AddPass(
            "GTAO",
            pass =>
            {
                occlusion = pass.CreateTexture("Ambient occlusion", desc);
                pass.ReadTexture(draw.Depth);
                pass.ReadTexture(draw.NormalRoughness);
                pass.WriteColor(occlusion, LoadOp.DontCare);
            },
            passContext =>
            {
                var commands = passContext.Commands;
                commands.SetPipeline(scene.Pipelines.Get(_pipeline));
                commands.SetConstantBuffer(scene.FrameConstants);
                commands.PushConstants(constants with
                {
                    DepthIndex = passContext.ResolveBindless(draw.Depth).Value,
                    NormalRoughnessIndex = passContext.ResolveBindless(draw.NormalRoughness).Value
                });
                commands.Draw(3, 1, 0, 0);
            });
        return occlusion;
    }
}
