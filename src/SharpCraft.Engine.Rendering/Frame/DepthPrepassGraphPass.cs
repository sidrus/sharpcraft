using System.Numerics;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Renders the depth, world-space normal and perceptual roughness, and velocity of every frustum-visible opaque chunk mesh and every
/// static mesh at the camera's screen size, without the texels the terrain pass cuts out, for the screen-space passes that read them.
/// </summary>
public static class DepthPrepassGraphPass
{
    private static readonly Vector4 _normalRoughnessClear = new(0.0f, 0.0f, 0.0f, 1.0f);

    private static readonly GraphicsPipelineKey _pipeline = new(
        "terrain_vs",
        "depth_prepass_ps",
        Format.Rgba16Float,
        CullMode.None,
        BlendMode.Opaque,
        new DepthTest(Format.D32Float, DepthCompare.Greater, true))
    {
        SecondColorFormat = Format.Rg16Float
    };

    private static readonly GraphicsPipelineKey _staticMeshPipeline = _pipeline with
    {
        VertexShader = "static_mesh_vs",
        PixelShader = "static_mesh_prepass_ps"
    };

    /// <summary>
    /// Adds the "Depth prepass" pass, which clears new depth, normal-roughness, and velocity textures and draws the visible chunk
    /// meshes and then every static mesh placement into them.
    /// </summary>
    /// <returns>The prepass targets.</returns>
    public static PrepassTargets Add(ScenePass scene, DepthPrepassDraw draw)
    {
        var camera = scene.Context.Camera;
        var visible = ChunkVisibility.SelectVisible(draw.Meshes, camera.ViewProjection);
        var material = TerrainGraphPass.CreateMaterialConstants(scene.Context.Pbr, draw.Materials);
        material.MaterialFlags &= TerrainGraphPass.SurfaceFlags;
        var depthDesc = new TextureDesc(camera.ScreenWidth, camera.ScreenHeight, 1, Format.D32Float, TextureUsage.DepthStencil | TextureUsage.ShaderResource);
        var normalRoughnessDesc = depthDesc with { Format = Format.Rgba16Float, Usage = TextureUsage.RenderTarget | TextureUsage.ShaderResource };
        var velocityDesc = normalRoughnessDesc with { Format = Format.Rg16Float };
        var targets = default(PrepassTargets);
        scene.Graph.AddPass(
            "Depth prepass",
            pass =>
            {
                targets = new PrepassTargets(
                    pass.CreateTexture("Prepass depth", depthDesc),
                    pass.CreateTexture("Normal roughness", normalRoughnessDesc),
                    pass.CreateTexture("Velocity", velocityDesc));
                foreach (var upload in draw.Uploads)
                {
                    pass.ReadBuffer(upload.Vertices, BarrierSync.VertexShading);
                    pass.ReadIndexBuffer(upload.Indices);
                }

                pass.WriteColor(targets.NormalRoughness, LoadOp.Clear, _normalRoughnessClear);
                pass.WriteColor(targets.Velocity, LoadOp.Clear);
                pass.WriteDepth(targets.Depth, LoadOp.Clear);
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

                commands.SetPipeline(scene.Pipelines.Get(_staticMeshPipeline));
                commands.SetConstantBuffer(scene.FrameConstants);
                foreach (var staticMesh in draw.StaticMeshes)
                {
                    staticMesh.Record(commands);
                }
            });
        return targets ?? throw new InvalidOperationException("The depth prepass declared no targets.");
    }
}
