using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Blends the sun disk billboard into the scene color at the far plane, behind any drawn geometry.
/// </summary>
public static class SunGraphPass
{
    private static readonly GraphicsPipelineKey _pipeline = new(
        "sun_vs",
        "sun_ps",
        Format.Rgba16Float,
        CullMode.None,
        BlendMode.AlphaBlend,
        new DepthTest(Format.D32Float, DepthCompare.GreaterEqual, false));

    /// <summary>
    /// Adds the sun pass, which draws nothing when <see cref="SunDiskConstants.Compute"/> returns null.
    /// </summary>
    public static void Add(ScenePass scene, SceneTargets targets)
    {
        var constants = SunDiskConstants.Compute(scene.Context.Lighting.Sun);
        scene.Graph.AddPass(
            "Sun",
            pass =>
            {
                pass.WriteColor(targets.Color, LoadOp.Load);
                pass.ReadDepth(targets.Depth);
            },
            context =>
            {
                if (constants is not { } disk)
                {
                    return;
                }

                context.Commands.SetPipeline(scene.Pipelines.Get(_pipeline));
                context.Commands.SetConstantBuffer(scene.FrameConstants);
                context.Commands.PushConstants(disk);
                context.Commands.Draw(6, 1, 0, 0);
            });
    }
}
