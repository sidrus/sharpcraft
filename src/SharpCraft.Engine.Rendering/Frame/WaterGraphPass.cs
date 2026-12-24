using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Shades every frustum-visible water mesh over a snapshot of the opaque scene, and the water medium around a camera in water.
/// </summary>
public static class WaterGraphPass
{
    private const uint SsrFlag = 1;
    private const uint AerialPerspectiveFlag = 2;

    private static readonly GraphicsPipelineKey _pipeline = new("water_vs", "water_ps", Format.Rgba16Float, CullMode.None, BlendMode.Opaque, null)
    {
        SecondColorFormat = Format.R32Float
    };

    /// <summary>
    /// Adds the "Opaque snapshot" and then the "Water" pass when a water mesh is in the frustum, with the "Hi-Z build" of the opaque
    /// depth between them when screen-space reflections are enabled. The water pass tests the opaque
    /// depth in its pixel shader, writes no depth, and writes the camera-to-surface distance of every water texel to "Water distance".
    /// With the camera in water it then adds the underwater medium.
    /// </summary>
    public static void Add(ScenePass scene, WaterDraw draw)
    {
        var context = scene.Context;
        var visible = ChunkVisibility.SelectVisible(draw.Meshes, context.Camera.ViewProjection);
        TextureRef? waterDistance = visible.Count == 0 ? null : AddWater(scene, draw, visible);
        if (context.IsUnderwater)
        {
            UnderwaterMediumGraphPass.Add(scene, new UnderwaterMediumDraw(draw.Targets, waterDistance));
        }
    }

    private static TextureRef AddWater(ScenePass scene, WaterDraw draw, IReadOnlyList<GpuChunkMesh> visible)
    {
        var context = scene.Context;
        var snapshot = OpaqueSnapshotGraphPass.Add(scene, draw.Targets.Color, "Opaque snapshot");
        var hiZ = context.Effects.UseSsr ? HiZGraphPass.Add(scene, new HiZDraw(draw.Targets.Depth, draw.HiZ)) : null;
        var distanceDesc = new TextureDesc(context.Camera.ScreenWidth, context.Camera.ScreenHeight, 1, Format.R32Float, TextureUsage.RenderTarget | TextureUsage.ShaderResource);
        var constants = new WaterConstants
        {
            NormalStrength = context.Pbr.NormalStrength,
            Flags = (hiZ is null ? 0 : SsrFlag) | (draw.AerialPerspective is null ? 0 : AerialPerspectiveFlag),
            HiZMipCount = (uint)(hiZ?.MipCount ?? 0)
        };
        var waterDistance = default(TextureRef);
        scene.Graph.AddPass(
            "Water",
            pass =>
            {
                waterDistance = pass.CreateTexture("Water distance", distanceDesc);
                foreach (var upload in draw.Uploads)
                {
                    pass.ReadBuffer(upload.Vertices, BarrierSync.VertexShading);
                    pass.ReadIndexBuffer(upload.Indices);
                }

                pass.ReadBuffer(draw.Clusters.CountsBuffer, BarrierSync.PixelShading);
                pass.ReadBuffer(draw.Clusters.IndicesBuffer, BarrierSync.PixelShading);
                pass.ReadTexture(snapshot);
                pass.ReadTexture(draw.Targets.Depth);
                if (hiZ is not null)
                {
                    pass.ReadTexture(hiZ.Texture);
                }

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
                pass.WriteColor(waterDistance, LoadOp.Clear);
            },
            passContext =>
            {
                var commands = passContext.Commands;
                var passConstants = constants with
                {
                    SceneColorIndex = passContext.ResolveBindless(snapshot).Value,
                    SceneDepthIndex = passContext.ResolveBindless(draw.Targets.Depth).Value,
                    AerialPerspectiveIndex = draw.AerialPerspective is { } atlas ? passContext.ResolveBindless(atlas).Value : 0,
                    HiZIndex = hiZ is null ? 0 : passContext.ResolveBindless(hiZ.Texture).Value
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
        return waterDistance;
    }
}
