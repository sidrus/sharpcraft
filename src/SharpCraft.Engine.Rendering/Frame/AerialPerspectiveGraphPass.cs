using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Renders the aerial perspective atlas and blends it over every scene texel that has depth.
/// </summary>
public static class AerialPerspectiveGraphPass
{
    private static readonly TextureDesc _atlasDesc = new(
        1024,
        32,
        1,
        Format.Rgba16Float,
        TextureUsage.RenderTarget | TextureUsage.ShaderResource);

    private static readonly GraphicsPipelineKey _lutPipeline = new(
        "fullscreen_vs",
        "aerial_perspective_lut_ps",
        Format.Rgba16Float,
        CullMode.None,
        BlendMode.Opaque,
        null);

    private static readonly GraphicsPipelineKey _compositePipeline = new(
        "fullscreen_vs",
        "aerial_perspective_ps",
        Format.Rgba16Float,
        CullMode.None,
        BlendMode.Transmittance,
        null);

    /// <summary>
    /// Adds the "Aerial perspective LUT" pass, which renders 32 depth slices of 32 by 32 texels side by side into a 1024 by 32
    /// atlas, and the "Aerial perspective" pass, which blends the scene color as scene times transmittance plus in-scatter at
    /// each texel's distance.
    /// </summary>
    /// <returns>The atlas, pre-exposed in-scatter in rgb and mean transmittance in alpha.</returns>
    public static TextureRef Add(ScenePass scene, AerialPerspectiveDraw draw)
    {
        var atmosphere = AtmosphereLutGraphPass.CreateConstants(scene.Context);
        var atlas = default(TextureRef);

        scene.Graph.AddPass(
            "Aerial perspective LUT",
            pass =>
            {
                atlas = pass.CreateTexture("Aerial perspective", _atlasDesc);
                pass.ReadTexture(draw.Luts.Transmittance);
                pass.ReadTexture(draw.Luts.MultipleScattering);
                pass.WriteColor(atlas, LoadOp.DontCare);
            },
            passContext =>
            {
                var commands = passContext.Commands;
                commands.SetPipeline(scene.Pipelines.Get(_lutPipeline));
                commands.SetConstantBuffer(scene.FrameConstants);
                commands.PushConstants(atmosphere with
                {
                    TransmittanceIndex = passContext.ResolveBindless(draw.Luts.Transmittance).Value,
                    MultipleScatteringIndex = passContext.ResolveBindless(draw.Luts.MultipleScattering).Value
                });
                commands.Draw(3, 1, 0, 0);
            });

        scene.Graph.AddPass(
            "Aerial perspective",
            pass =>
            {
                pass.ReadTexture(atlas);
                pass.ReadTexture(draw.Targets.Depth);
                pass.WriteColor(draw.Targets.Color, LoadOp.Load);
            },
            passContext =>
            {
                var commands = passContext.Commands;
                commands.SetPipeline(scene.Pipelines.Get(_compositePipeline));
                commands.SetConstantBuffer(scene.FrameConstants);
                commands.PushConstants(new AerialPerspectiveConstants
                {
                    AtlasIndex = passContext.ResolveBindless(atlas).Value,
                    DepthIndex = passContext.ResolveBindless(draw.Targets.Depth).Value
                });
                commands.Draw(3, 1, 0, 0);
            });

        return atlas;
    }
}
