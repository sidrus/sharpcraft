using System.Numerics;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Creates the scene targets and fills the scene color with the sky-view LUT, the night sky, and the moon.
/// </summary>
public static class SkyGraphPass
{
    private static readonly Vector3 _moonColor = new(0.5f, 0.6f, 1.0f);
    private static readonly Vector4 _black = new(0.0f, 0.0f, 0.0f, 1.0f);
    private static readonly GraphicsPipelineKey _pipeline = new(
        "fullscreen_vs",
        "sky_ps",
        Format.Rgba16Float,
        CullMode.None,
        BlendMode.Opaque,
        new DepthTest(Format.D32Float, DepthCompare.GreaterEqual, false));

    /// <summary>
    /// Adds the sky pass, which clears the new scene color to black and the new depth to 0 and draws the sky at the far plane.
    /// </summary>
    /// <param name="scene">The frame's scene inputs.</param>
    /// <param name="luts">The frame's atmosphere LUTs, of which the pass samples the sky view.</param>
    /// <returns>The scene color and depth.</returns>
    public static SceneTargets Add(ScenePass scene, AtmosphereLuts luts)
    {
        var camera = scene.Context.Camera;
        var colorDesc = new TextureDesc(camera.ScreenWidth, camera.ScreenHeight, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.ShaderResource);
        var depthDesc = new TextureDesc(camera.ScreenWidth, camera.ScreenHeight, 1, Format.D32Float, TextureUsage.DepthStencil | TextureUsage.ShaderResource);
        var constants = CreateConstants(scene.Context);
        var targets = default(SceneTargets);
        scene.Graph.AddPass(
            "Sky",
            pass =>
            {
                targets = new SceneTargets(pass.CreateTexture("Scene color", colorDesc), pass.CreateTexture("Scene depth", depthDesc));
                pass.ReadTexture(luts.SkyView);
                pass.WriteColor(targets.Color, LoadOp.Clear, _black);
                pass.WriteDepth(targets.Depth, LoadOp.Clear);
            },
            context =>
            {
                context.Commands.SetPipeline(scene.Pipelines.Get(_pipeline));
                context.Commands.SetConstantBuffer(scene.FrameConstants);
                context.Commands.PushConstants(constants with { SkyViewIndex = context.ResolveBindless(luts.SkyView).Value });
                context.Commands.Draw(3, 1, 0, 0);
            });
        return targets ?? throw new InvalidOperationException("The sky pass declared no targets.");
    }

    private static SkyConstants CreateConstants(RenderContext context)
    {
        var preExposure = context.Lighting.PreExposure;
        return new SkyConstants
        {
            MoonDirection = -FrameConstantsUpload.ResolveSunDirection(context),
            MoonLuminance = Photometry.FullMoonLuminance * preExposure,
            MoonColor = _moonColor,
            NightSkyLuminance = Photometry.NightSkyLuminance * preExposure
        };
    }
}
