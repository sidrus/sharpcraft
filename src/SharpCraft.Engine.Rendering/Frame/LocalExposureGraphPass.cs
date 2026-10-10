using System.Numerics;
using SharpCraft.Engine.Rendering.Exposure;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Builds the local exposure base layer, a half-resolution log-luminance pyramid of the HDR scene with one texture per level.
/// </summary>
public static class LocalExposureGraphPass
{
    private static readonly GraphicsPipelineKey _basePipeline = new("fullscreen_vs", "log_luminance_ps", Format.R16Float, CullMode.None, BlendMode.Opaque, null);
    private static readonly GraphicsPipelineKey _downsamplePipeline = new("fullscreen_vs", "log_luminance_downsample_ps", Format.R16Float, CullMode.None, BlendMode.Opaque, null);

    /// <summary>
    /// Adds the "Log luminance" pass, which averages the scene color into level 0, and one "Log luminance level i" pass per further level.
    /// </summary>
    /// <returns>The region and frame levels.</returns>
    public static LocalExposureLevels Add(ScenePass scene, TextureRef sceneColor)
    {
        var camera = scene.Context.Camera;
        var sizes = LocalExposurePyramid.CalculateLevelSizes(camera.ScreenWidth, camera.ScreenHeight);
        var levels = new TextureRef[sizes.Count];
        var source = sceneColor;
        var sourceTexelSize = new Vector2(1.0f / camera.ScreenWidth, 1.0f / camera.ScreenHeight);
        for (var level = 0; level < sizes.Count; level++)
        {
            var input = source;
            var texelSize = sourceTexelSize;
            var pipeline = level == 0 ? _basePipeline : _downsamplePipeline;
            var name = level == 0 ? "Log luminance" : $"Log luminance level {level}";
            var textureName = $"Log luminance level {level}";
            var desc = new TextureDesc(sizes[level].Width, sizes[level].Height, 1, Format.R16Float, TextureUsage.RenderTarget | TextureUsage.ShaderResource);
            var target = default(TextureRef);
            scene.Graph.AddPass(
                name,
                pass =>
                {
                    target = pass.CreateTexture(textureName, desc);
                    pass.ReadTexture(input);
                    pass.WriteColor(target, LoadOp.DontCare);
                },
                context =>
                {
                    context.Commands.SetPipeline(scene.Pipelines.Get(pipeline));
                    context.Commands.PushConstants(new LogLuminanceConstants { SourceIndex = context.ResolveBindless(input).Value, SourceTexelSize = texelSize });
                    context.Commands.Draw(3, 1, 0, 0);
                });
            levels[level] = target;
            source = target;
            sourceTexelSize = new Vector2(1.0f / sizes[level].Width, 1.0f / sizes[level].Height);
        }

        return new LocalExposureLevels(levels[LocalExposurePyramid.FindRegionLevel(levels.Length)], levels[^1]);
    }
}
