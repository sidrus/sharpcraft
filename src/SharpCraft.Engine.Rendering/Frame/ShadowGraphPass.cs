using System.Numerics;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Renders every resident opaque chunk mesh into each cascade layer of the sun's shadow map.
/// </summary>
public static class ShadowGraphPass
{
    private static readonly GraphicsPipelineKey _pipeline = new(
        "shadow_vs",
        "shadow_ps",
        Format.Unknown,
        CullMode.None,
        BlendMode.Opaque,
        new DepthTest(Format.D32Float, DepthCompare.Greater, true, Clamp: true));

    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);

    /// <summary>
    /// Imports the shadow map with undefined contents and adds one pass per cascade, which clears its layer and draws the casters.
    /// </summary>
    /// <returns>The imported shadow map, for the passes that sample it.</returns>
    public static TextureRef Add(ScenePass scene, ShadowDraw draw)
    {
        var map = scene.Graph.ImportTexture("Shadow map", draw.Map.Texture, draw.Map.Desc, _undefined, null);
        var matrices = draw.Cascades.LightSpaceMatrices;
        for (var cascade = 0; cascade < matrices.Length; cascade++)
        {
            var layer = map.SelectLayer(cascade);
            var viewProjection = matrices[cascade];
            scene.Graph.AddPass(
                $"Shadow cascade {cascade}",
                pass =>
                {
                    foreach (var upload in draw.Uploads)
                    {
                        pass.ReadBuffer(upload.Vertices, BarrierSync.VertexShading);
                        pass.ReadIndexBuffer(upload.Indices);
                    }

                    pass.WriteDepth(layer, LoadOp.Clear);
                },
                context => Record(context.Commands, scene.Pipelines, draw, viewProjection));
        }

        return map;
    }

    private static void Record(ICommandList commands, PipelineLibrary pipelines, ShadowDraw draw, Matrix4x4 viewProjection)
    {
        commands.SetPipeline(pipelines.Get(_pipeline));
        commands.SetConstantBuffer(draw.Map.WriteViewConstants(viewProjection));
        foreach (var mesh in draw.Meshes)
        {
            commands.PushConstants(new ShadowCasterConstants { ChunkOrigin = mesh.Origin, VertexBufferIndex = mesh.VertexView.Value });
            commands.SetIndexBuffer(mesh.Indices, IndexFormat.UInt32, 0);
            commands.DrawIndexed(mesh.IndexCount, 1, 0, 0, 0);
        }
    }
}
