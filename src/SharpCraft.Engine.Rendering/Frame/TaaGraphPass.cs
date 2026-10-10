using System.Numerics;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Temporal;
using SharpCraft.Engine.Rhi;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Resolves the jittered scene color against the history, reprojected with the camera's unjittered view-projection, into the next
/// history texture.
/// </summary>
public static class TaaGraphPass
{
    private const float BlendFactor = 0.1f;

    private static readonly GraphicsPipelineKey _pipeline = new("fullscreen_vs", "taa_resolve_ps", Format.Rgba16Float, CullMode.None, BlendMode.Opaque, null);
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _resolved = new(BarrierSync.PixelShading | BarrierSync.ComputeShading, BarrierAccess.ShaderResource, TextureLayout.ShaderResource);

    /// <summary>
    /// Prepares the history at the camera's screen size, adds the "TAA resolve" pass, and advances the history to the texture it writes.
    /// </summary>
    /// <returns>The resolved texture, which ends the graph readable by pixel and compute shaders.</returns>
    public static TextureRef Add(ScenePass scene, TaaDraw draw)
    {
        var camera = scene.Context.Camera;
        var history = draw.History;
        history.Prepare(new Extent2D(camera.ScreenWidth, camera.ScreenHeight));
        var viewProjection = camera.ViewProjection;
        if (!Matrix4x4.Invert(viewProjection, out var inverseViewProjection))
        {
            throw new ArgumentException("The camera's view-projection has no inverse.", nameof(scene));
        }

        var preExposure = scene.Context.Lighting.PreExposure;
        var hasHistory = history.State == TemporalHistoryState.Resolved;
        var constants = new TaaConstants
        {
            InverseViewProjection = inverseViewProjection,
            PreviousViewProjection = history.PreviousViewProjection,
            HistoryValid = hasHistory ? 1u : 0u,
            TexelSize = new Vector2(1.0f / camera.ScreenWidth, 1.0f / camera.ScreenHeight),
            BlendFactor = BlendFactor,
            HistoryScale = history.CalculateHistoryScale(preExposure)
        };
        var graph = scene.Graph;
        var read = graph.ImportTexture("TAA history", history.ReadTexture, history.Desc, hasHistory ? _resolved : _undefined, _resolved);
        var target = graph.ImportTexture("TAA resolved", history.WriteTexture, history.Desc, _undefined, _resolved);
        graph.AddPass(
            "TAA resolve",
            pass =>
            {
                pass.ReadTexture(draw.SceneColor);
                pass.ReadTexture(draw.SceneDepth);
                pass.ReadTexture(read);
                pass.WriteColor(target, LoadOp.DontCare);
            },
            context =>
            {
                var passConstants = constants with
                {
                    CurrentIndex = context.ResolveBindless(draw.SceneColor).Value,
                    HistoryIndex = context.ResolveBindless(read).Value,
                    DepthIndex = context.ResolveBindless(draw.SceneDepth).Value
                };
                context.Commands.SetPipeline(scene.Pipelines.Get(_pipeline));
                context.Commands.SetConstantBuffer(history.WriteConstants(passConstants));
                context.Commands.Draw(3, 1, 0, 0);
            });
        history.Advance(viewProjection, preExposure);
        return target;
    }
}
