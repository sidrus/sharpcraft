using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Draws every frustum-visible chunk's opaque mesh lit by the sun under its cascaded and contact shadows, the clustered point lights, and the image-based
/// or fallback ambient darkened by the screen-space ambient occlusion, followed by the static meshes.
/// </summary>
public static class TerrainGraphPass
{
    private const uint NormalMapFlag = 1;
    private const uint AmbientOcclusionMapFlag = 2;
    private const uint SpecularMapFlag = 4;
    private const uint ParallaxFlag = 8;
    private const uint ScreenOcclusionFlag = 16;
    private const uint ContactShadowFlag = 32;
    private const float LabPbrParallaxDepth = 0.25f;

    internal const uint SurfaceFlags = NormalMapFlag | AmbientOcclusionMapFlag | SpecularMapFlag;

    private static readonly GraphicsPipelineKey _pipeline = new(
        "terrain_vs",
        "terrain_ps",
        Format.Rgba16Float,
        CullMode.None,
        BlendMode.Opaque,
        new DepthTest(Format.D32Float, DepthCompare.Greater, true));

    private static readonly GraphicsPipelineKey _staticMeshPipeline = _pipeline with
    {
        VertexShader = "static_mesh_vs",
        PixelShader = "static_mesh_ps"
    };

    /// <summary>
    /// Adds the terrain pass, which waits on this frame's chunk uploads and cluster culling, and draws the chunks and then
    /// every static mesh placement over the sky with depth testing and writes.
    /// </summary>
    public static void Add(ScenePass scene, TerrainDraw draw)
    {
        var visible = ChunkVisibility.SelectVisible(draw.Meshes, scene.Context.Camera.ViewProjection);
        var material = CreateMaterialConstants(scene.Context.Pbr, draw.Materials);
        if (draw.AmbientOcclusion is not null)
        {
            material.MaterialFlags |= ScreenOcclusionFlag;
        }

        if (draw.ContactShadows is not null)
        {
            material.MaterialFlags |= ContactShadowFlag;
        }

        scene.Graph.AddPass(
            "Terrain",
            pass =>
            {
                foreach (var upload in draw.Uploads)
                {
                    pass.ReadBuffer(upload.Vertices, BarrierSync.VertexShading);
                    pass.ReadIndexBuffer(upload.Indices);
                }

                pass.ReadBuffer(draw.Clusters.CountsBuffer, BarrierSync.PixelShading);
                pass.ReadBuffer(draw.Clusters.IndicesBuffer, BarrierSync.PixelShading);
                if (draw.ShadowMap is { } shadowMap)
                {
                    pass.ReadTexture(shadowMap, BarrierSync.PixelShading);
                }

                if (draw.AmbientOcclusion is { } ambientOcclusion)
                {
                    pass.ReadTexture(ambientOcclusion, BarrierSync.PixelShading);
                }

                if (draw.ContactShadows is { } contactShadows)
                {
                    pass.ReadTexture(contactShadows, BarrierSync.PixelShading);
                }

                if (draw.Occupancy is { } occupancy)
                {
                    pass.ReadBuffer(occupancy, BarrierSync.PixelShading);
                }

                pass.WriteColor(draw.Targets.Color, LoadOp.Load);
                pass.WriteDepth(draw.Targets.Depth, LoadOp.Load);
            },
            context =>
            {
                var commands = context.Commands;
                var frameMaterial = material with
                {
                    ScreenOcclusionIndex = draw.AmbientOcclusion is { } ambientOcclusion ? context.ResolveBindless(ambientOcclusion).Value : 0,
                    ContactShadowIndex = draw.ContactShadows is { } contactShadows ? context.ResolveBindless(contactShadows).Value : 0
                };
                commands.SetPipeline(scene.Pipelines.Get(_pipeline));
                commands.SetConstantBuffer(scene.FrameConstants);
                foreach (var mesh in visible)
                {
                    commands.PushConstants(frameMaterial with { ChunkOrigin = mesh.Origin, VertexBufferIndex = mesh.VertexView.Value });
                    commands.SetIndexBuffer(mesh.Indices, IndexFormat.UInt32, 0);
                    commands.DrawIndexed(mesh.IndexCount, 1, 0, 0, 0);
                }

                commands.SetPipeline(scene.Pipelines.Get(_staticMeshPipeline));
                commands.SetConstantBuffer(scene.FrameConstants);
                foreach (var staticMesh in draw.StaticMeshes)
                {
                    staticMesh.Record(commands);
                }
            });
    }

    internal static TerrainConstants CreateMaterialConstants(PbrSettings pbr, TerrainMaterials materials) => new()
    {
        AlbedoIndex = materials.Albedo.Value,
        NormalIndex = materials.Normal.Value,
        SpecularIndex = materials.Specular.Value,
        MaterialFlags = (pbr.UseNormalMap ? NormalMapFlag : 0)
            | (pbr.UseAoMap ? AmbientOcclusionMapFlag : 0)
            | (pbr.UseSpecularMap ? SpecularMapFlag : 0)
            | (pbr.UseParallax ? ParallaxFlag : 0),
        NormalStrength = pbr.NormalStrength,
        AmbientOcclusionStrength = pbr.AoMapStrength,
        ParallaxDepth = LabPbrParallaxDepth
    };
}
