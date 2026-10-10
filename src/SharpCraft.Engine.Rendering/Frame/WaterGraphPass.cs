using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Blends every frustum-visible water mesh into the scene color, with screen-space reflections of the opaque scene when enabled.
/// </summary>
public static class WaterGraphPass
{
    private const uint SsrFlag = 1;
    private const uint AerialPerspectiveFlag = 2;

    private static readonly GraphicsPipelineKey _pipeline = new("water_vs", "water_ps", Format.Rgba16Float, CullMode.None, BlendMode.AlphaBlend, null);

    /// <summary>
    /// Adds the opaque snapshot when screen-space reflections are enabled and then the "Water" pass, which tests the opaque
    /// depth in its pixel shader and writes no depth. Adds nothing when no water mesh is in the frustum.
    /// </summary>
    public static void Add(ScenePass scene, WaterDraw draw)
    {
        var context = scene.Context;
        var visible = ChunkVisibility.SelectVisible(draw.Meshes, context.Camera.ViewProjection);
        if (visible.Count == 0)
        {
            return;
        }

        var useSsr = context.Effects.UseSsr;
        TextureRef? snapshot = useSsr ? OpaqueSnapshotGraphPass.Add(scene, draw.Targets.Color) : null;
        var constants = new WaterConstants
        {
            NormalStrength = context.Pbr.NormalStrength,
            Flags = (useSsr ? SsrFlag : 0) | (draw.AerialPerspective is null ? 0 : AerialPerspectiveFlag)
        };
        scene.Graph.AddPass(
            "Water",
            pass =>
            {
                foreach (var upload in draw.Uploads)
                {
                    pass.ReadBuffer(upload.Vertices, BarrierSync.VertexShading);
                    pass.ReadIndexBuffer(upload.Indices);
                }

                pass.ReadBuffer(draw.Clusters.CountsBuffer, BarrierSync.PixelShading);
                pass.ReadBuffer(draw.Clusters.IndicesBuffer, BarrierSync.PixelShading);
                if (snapshot is { } opaqueColor)
                {
                    pass.ReadTexture(opaqueColor);
                }

                pass.ReadTexture(draw.Targets.Depth);
                if (draw.ShadowMap is { } shadowMap)
                {
                    pass.ReadTexture(shadowMap);
                }

                if (draw.AerialPerspective is { } atlas)
                {
                    pass.ReadTexture(atlas);
                }

                if (draw.Occupancy is { } occupancy)
                {
                    pass.ReadBuffer(occupancy, BarrierSync.PixelShading);
                }

                pass.WriteColor(draw.Targets.Color, LoadOp.Load);
            },
            passContext =>
            {
                var commands = passContext.Commands;
                var passConstants = constants with
                {
                    SceneColorIndex = snapshot is { } opaqueColor ? passContext.ResolveBindless(opaqueColor).Value : 0,
                    SceneDepthIndex = passContext.ResolveBindless(draw.Targets.Depth).Value,
                    AerialPerspectiveIndex = draw.AerialPerspective is { } atlas ? passContext.ResolveBindless(atlas).Value : 0
                };
                commands.SetPipeline(scene.Pipelines.Get(_pipeline));
                commands.SetConstantBuffer(scene.FrameConstants);
                foreach (var mesh in visible)
                {
                    commands.PushConstants(passConstants with { ChunkOrigin = mesh.Origin, VertexBufferIndex = mesh.VertexView.Value });
                    commands.SetIndexBuffer(mesh.Indices, IndexFormat.UInt32, 0);
                    commands.DrawIndexed(mesh.IndexCount, 1, 0, 0, 0);
                }
            });
    }
}
