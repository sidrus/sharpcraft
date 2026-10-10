using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Ray-marches height fog with shadowed sun shafts at half resolution and blends it into the scene color.
/// </summary>
public static class VolumetricGraphPass
{
    private const int JitterPeriod = 8;

    private static readonly GraphicsPipelineKey _marchPipeline = new(
        "fullscreen_vs",
        "volumetric_march_ps",
        Format.Rgba16Float,
        CullMode.None,
        BlendMode.Opaque,
        null);

    private static readonly GraphicsPipelineKey _compositePipeline = new(
        "fullscreen_vs",
        "volumetric_composite_ps",
        Format.Rgba16Float,
        CullMode.None,
        BlendMode.Transmittance,
        null);

    /// <summary>
    /// Adds the "Volumetric march" pass, which writes in-scatter and transmittance into a half-resolution texture, and the
    /// "Volumetric composite" pass, which upsamples it and blends the scene color as scene times transmittance plus in-scatter.
    /// </summary>
    public static void Add(ScenePass scene, VolumetricDraw draw)
    {
        var context = scene.Context;
        var camera = context.Camera;
        var scatterDesc = new TextureDesc(
            Math.Max(1, camera.ScreenWidth / 2),
            Math.Max(1, camera.ScreenHeight / 2),
            1,
            Format.Rgba16Float,
            TextureUsage.RenderTarget | TextureUsage.ShaderResource);
        var marchConstants = new VolumetricMarchConstants
        {
            Steps = (uint)Math.Max(1, draw.Samples),
            FrameJitter = draw.FrameIndex % JitterPeriod / (float)JitterPeriod,
            Density = draw.Density,
            Extinction = draw.Extinction,
            Intensity = draw.Intensity,
            MieG = context.Atmosphere.MieG,
            MaxDistance = ShadowMapSettings.ShadowDistance,
            FogColor = context.Fog.FogColor
        };
        var scatter = default(TextureRef);

        scene.Graph.AddPass(
            "Volumetric march",
            pass =>
            {
                scatter = pass.CreateTexture("Volumetric scatter", scatterDesc);
                pass.ReadTexture(draw.Targets.Depth);
                if (draw.ShadowMap is { } shadowMap)
                {
                    pass.ReadTexture(shadowMap);
                }

                pass.WriteColor(scatter, LoadOp.DontCare);
            },
            passContext =>
            {
                var commands = passContext.Commands;
                commands.SetPipeline(scene.Pipelines.Get(_marchPipeline));
                commands.SetConstantBuffer(scene.FrameConstants);
                commands.PushConstants(marchConstants with { DepthIndex = passContext.ResolveBindless(draw.Targets.Depth).Value });
                commands.Draw(3, 1, 0, 0);
            });

        scene.Graph.AddPass(
            "Volumetric composite",
            pass =>
            {
                pass.ReadTexture(scatter);
                pass.ReadTexture(draw.Targets.Depth);
                pass.WriteColor(draw.Targets.Color, LoadOp.Load);
            },
            passContext =>
            {
                var commands = passContext.Commands;
                commands.SetPipeline(scene.Pipelines.Get(_compositePipeline));
                commands.PushConstants(new VolumetricCompositeConstants
                {
                    ScatterIndex = passContext.ResolveBindless(scatter).Value,
                    DepthIndex = passContext.ResolveBindless(draw.Targets.Depth).Value,
                    Near = camera.Projection.M43
                });
                commands.Draw(3, 1, 0, 0);
            });
    }
}
