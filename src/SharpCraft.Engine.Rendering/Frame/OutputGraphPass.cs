using System.Numerics;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Composites the bloom into the resolved HDR scene, applies the adapted and local exposure, and resolves it into the display
/// target with the ACES Hill tone map.
/// </summary>
public static class OutputGraphPass
{
    private const uint BloomFlag = 1;
    private const uint LocalExposureFlag = 2;
    private const uint UpscaleFlag = 4;

    /// <summary>
    /// Adds the output pass, which overwrites every texel of the display target and filters the scene bilinearly when the target has another size.
    /// </summary>
    public static void Add(ScenePass scene, OutputDraw draw)
    {
        var context = scene.Context;
        var pipeline = new GraphicsPipelineKey("fullscreen_vs", "output_ps", draw.TargetFormat, CullMode.None, BlendMode.Opaque, null);
        var sceneSize = new Extent2D(context.Camera.ScreenWidth, context.Camera.ScreenHeight);
        var constants = new OutputConstants
        {
            Exposure = context.Exposure.Exposure / context.Lighting.PreExposure,
            Underwater = context.IsUnderwater ? 1u : 0u,
            Time = context.Time,
            InverseScreenSize = Vector2.One / new Vector2(context.Camera.ScreenWidth, context.Camera.ScreenHeight),
            ExposureIndex = draw.Exposure.View.Value,
            BloomStrength = draw.BloomStrength,
            LocalStrength = context.Exposure.LocalExposureStrength,
            Flags = (draw.Bloom is null ? 0 : BloomFlag) | (draw.LocalExposure is null ? 0 : LocalExposureFlag) | (draw.TargetSize == sceneSize ? 0 : UpscaleFlag)
        };
        scene.Graph.AddPass(
            "Output",
            pass =>
            {
                pass.ReadTexture(draw.SceneColor);
                pass.ReadBuffer(draw.Exposure.Buffer, BarrierSync.PixelShading);
                if (draw.Bloom is { } bloom)
                {
                    pass.ReadTexture(bloom);
                }

                if (draw.LocalExposure is { } levels)
                {
                    pass.ReadTexture(levels.Region);
                    pass.ReadTexture(levels.Frame);
                }

                pass.WriteColor(draw.Target, LoadOp.DontCare);
            },
            passContext =>
            {
                var frameConstants = constants with
                {
                    SceneTextureIndex = passContext.ResolveBindless(draw.SceneColor).Value,
                    BloomIndex = draw.Bloom is { } bloom ? passContext.ResolveBindless(bloom).Value : 0,
                    LocalRegionIndex = draw.LocalExposure is { } regionLevels ? passContext.ResolveBindless(regionLevels.Region).Value : 0,
                    LocalFrameIndex = draw.LocalExposure is { } frameLevels ? passContext.ResolveBindless(frameLevels.Frame).Value : 0
                };
                passContext.Commands.SetPipeline(scene.Pipelines.Get(pipeline));
                passContext.Commands.SetConstantBuffer(scene.FrameConstants);
                passContext.Commands.PushConstants(frameConstants);
                passContext.Commands.Draw(3, 1, 0, 0);
            });
    }
}
