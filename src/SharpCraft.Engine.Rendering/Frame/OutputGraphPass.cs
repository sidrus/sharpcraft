using System.Numerics;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Resolves the HDR scene color into the display target with the manual physical-camera exposure and the ACES Hill tone map.
/// </summary>
public static class OutputGraphPass
{
    /// <summary>
    /// Adds the output pass, which overwrites every texel of the display target.
    /// </summary>
    public static void Add(ScenePass scene, OutputDraw draw)
    {
        var context = scene.Context;
        var pipeline = new GraphicsPipelineKey("fullscreen_vs", "output_ps", draw.TargetFormat, CullMode.None, BlendMode.Opaque, null);
        var exposure = ManualExposure.Compute(
            Sun.ElevationOf(FrameConstantsUpload.ResolveSunDirection(context)),
            context.Lighting.PreExposure,
            context.Exposure.Exposure);
        var inverseScreenSize = Vector2.One / new Vector2(context.Camera.ScreenWidth, context.Camera.ScreenHeight);
        scene.Graph.AddPass(
            "Output",
            pass =>
            {
                pass.ReadTexture(draw.SceneColor);
                pass.WriteColor(draw.Target, LoadOp.DontCare);
            },
            passContext =>
            {
                passContext.Commands.SetPipeline(scene.Pipelines.Get(pipeline));
                passContext.Commands.SetConstantBuffer(scene.FrameConstants);
                passContext.Commands.PushConstants(new OutputConstants
                {
                    SceneTextureIndex = passContext.ResolveBindless(draw.SceneColor).Value,
                    Exposure = exposure,
                    Underwater = context.IsUnderwater ? 1u : 0u,
                    Time = context.Time,
                    InverseScreenSize = inverseScreenSize
                });
                passContext.Commands.Draw(3, 1, 0, 0);
            });
    }
}
