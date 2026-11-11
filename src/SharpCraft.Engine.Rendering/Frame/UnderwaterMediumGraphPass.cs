using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Attenuates and in-scatters the scene color through the water between the camera and each texel's surface.
/// </summary>
public static class UnderwaterMediumGraphPass
{
    private const uint WaterDistanceFlag = 1;

    private static readonly GraphicsPipelineKey _pipeline = new("fullscreen_vs", "underwater_medium_ps", Format.Rgba16Float, CullMode.None, BlendMode.Opaque, null);

    /// <summary>
    /// Adds the "Underwater snapshot" copy of the scene color and the "Underwater medium" pass, which writes every scene color texel
    /// as the snapshot times the water's transmittance plus its in-scatter over the distance to the water surface or the opaque surface.
    /// </summary>
    public static void Add(ScenePass scene, UnderwaterMediumDraw draw)
    {
        var snapshot = OpaqueSnapshotGraphPass.Add(scene, draw.Targets.Color, "Underwater snapshot");
        scene.Graph.AddPass(
            "Underwater medium",
            pass =>
            {
                pass.ReadTexture(snapshot);
                pass.ReadTexture(draw.Targets.Depth);
                if (draw.WaterDistance is { } waterDistance)
                {
                    pass.ReadTexture(waterDistance);
                }

                pass.WriteColor(draw.Targets.Color, LoadOp.DontCare);
            },
            context =>
            {
                var constants = new UnderwaterMediumConstants
                {
                    SnapshotIndex = context.ResolveBindless(snapshot).Value,
                    SceneDepthIndex = context.ResolveBindless(draw.Targets.Depth).Value,
                    WaterDistanceIndex = draw.WaterDistance is { } waterDistance ? context.ResolveBindless(waterDistance).Value : 0,
                    Flags = draw.WaterDistance is null ? 0 : WaterDistanceFlag
                };
                context.Commands.SetPipeline(scene.Pipelines.Get(_pipeline));
                context.Commands.SetConstantBuffer(scene.FrameConstants);
                context.Commands.PushConstants(constants);
                context.Commands.Draw(3, 1, 0, 0);
            });
    }
}
