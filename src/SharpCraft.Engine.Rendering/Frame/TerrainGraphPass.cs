using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Draws every frustum-visible chunk's opaque mesh lit by the unshadowed sun.
/// </summary>
public static class TerrainGraphPass
{
    private const uint NormalMapFlag = 1;
    private const uint AmbientOcclusionMapFlag = 2;
    private const uint MetallicMapFlag = 4;
    private const uint RoughnessMapFlag = 8;

    private static readonly GraphicsPipelineKey _pipeline = new(
        "terrain_vs",
        "terrain_ps",
        Format.Rgba16Float,
        CullMode.None,
        BlendMode.Opaque,
        new DepthTest(Format.D32Float, DepthCompare.Greater, true));

    /// <summary>
    /// Adds the terrain pass, which waits on this frame's chunk uploads and draws over the sky with depth testing and writes.
    /// </summary>
    public static void Add(ScenePass scene, TerrainDraw draw)
    {
        var visible = ChunkVisibility.SelectVisible(draw.Meshes, scene.Context.Camera.ViewProjection);
        var material = CreateMaterialConstants(scene.Context.Pbr, draw.Materials);
        scene.Graph.AddPass(
            "Terrain",
            pass =>
            {
                foreach (var upload in draw.Uploads)
                {
                    pass.ReadBuffer(upload.Vertices, BarrierSync.VertexShading);
                    pass.ReadIndexBuffer(upload.Indices);
                }

                pass.WriteColor(draw.Targets.Color, LoadOp.Load);
                pass.WriteDepth(draw.Targets.Depth, LoadOp.Load);
            },
            context =>
            {
                var commands = context.Commands;
                commands.SetPipeline(scene.Pipelines.Get(_pipeline));
                commands.SetConstantBuffer(scene.FrameConstants);
                foreach (var mesh in visible)
                {
                    commands.PushConstants(material with { ChunkOrigin = mesh.Origin, VertexBufferIndex = mesh.VertexView.Value });
                    commands.SetIndexBuffer(mesh.Indices, IndexFormat.UInt32, 0);
                    commands.DrawIndexed(mesh.IndexCount, 1, 0, 0, 0);
                }
            });
    }

    private static TerrainConstants CreateMaterialConstants(PbrSettings pbr, TerrainMaterials materials) => new()
    {
        AlbedoIndex = materials.Albedo.Value,
        NormalIndex = materials.Normal.Value,
        AmbientOcclusionIndex = materials.AmbientOcclusion.Value,
        MetallicIndex = materials.Metallic.Value,
        RoughnessIndex = materials.Roughness.Value,
        MaterialFlags = (pbr.UseNormalMap ? NormalMapFlag : 0)
            | (pbr.UseAoMap ? AmbientOcclusionMapFlag : 0)
            | (pbr.UseMetallicMap ? MetallicMapFlag : 0)
            | (pbr.UseRoughnessMap ? RoughnessMapFlag : 0),
        NormalStrength = pbr.NormalStrength,
        AmbientOcclusionStrength = pbr.AoMapStrength,
        MetallicStrength = pbr.MetallicStrength,
        RoughnessStrength = pbr.RoughnessStrength
    };
}
