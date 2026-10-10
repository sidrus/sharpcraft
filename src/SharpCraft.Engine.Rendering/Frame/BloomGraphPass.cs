using System.Numerics;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Builds the dual-filter HDR bloom pyramid from the scene color.
/// </summary>
public static class BloomGraphPass
{
    private static readonly GraphicsPipelineKey _downPipeline = new("fullscreen_vs", "bloom_down_ps", Format.Rgba16Float, CullMode.None, BlendMode.Opaque, null);
    private static readonly GraphicsPipelineKey _upPipeline = new("fullscreen_vs", "bloom_up_ps", Format.Rgba16Float, CullMode.None, BlendMode.Opaque, null);

    /// <summary>
    /// Adds a "Bloom down i" pass per level of <see cref="BloomPyramid.CalculateLevelSizes"/>, then a "Bloom up i" pass per level from the second smallest up to level 0.
    /// </summary>
    /// <returns>The bloom at level 0, or null when the source is too small for any level.</returns>
    public static TextureRef? Add(ScenePass scene, BloomDraw draw)
    {
        var sizes = BloomPyramid.CalculateLevelSizes(draw.Width, draw.Height);
        if (sizes.Count == 0)
        {
            return null;
        }

        var down = new TextureRef[sizes.Count];
        for (var level = 0; level < sizes.Count; level++)
        {
            var name = $"Bloom down {level}";
            var source = level == 0 ? draw.Source : down[level - 1];
            var sourceSize = level == 0 ? new Extent2D(draw.Width, draw.Height) : sizes[level - 1];
            var constants = new BloomDownConstants
            {
                FirstPass = level == 0 ? 1u : 0u,
                Threshold = draw.Threshold,
                MaxLuminance = draw.MaxLuminance,
                SourceTexelSize = CalculateTexelSize(sourceSize)
            };
            var desc = CreateDesc(sizes[level]);
            var target = default(TextureRef);
            scene.Graph.AddPass(
                name,
                pass =>
                {
                    target = pass.CreateTexture(name, desc);
                    pass.ReadTexture(source);
                    pass.WriteColor(target, LoadOp.DontCare);
                },
                context =>
                {
                    context.Commands.SetPipeline(scene.Pipelines.Get(_downPipeline));
                    context.Commands.PushConstants(constants with { SourceIndex = context.ResolveBindless(source).Value });
                    context.Commands.Draw(3, 1, 0, 0);
                });
            down[level] = target;
        }

        var result = down[^1];
        for (var level = sizes.Count - 2; level >= 0; level--)
        {
            var name = $"Bloom up {level}";
            var smaller = result;
            var downsampled = down[level];
            var constants = new BloomUpConstants
            {
                SourceTexelSize = CalculateTexelSize(sizes[level + 1]),
                Weight = BloomPyramid.CalculateUpsampleWeight(sizes.Count, level)
            };
            var desc = CreateDesc(sizes[level]);
            var target = default(TextureRef);
            scene.Graph.AddPass(
                name,
                pass =>
                {
                    target = pass.CreateTexture(name, desc);
                    pass.ReadTexture(smaller);
                    pass.ReadTexture(downsampled);
                    pass.WriteColor(target, LoadOp.DontCare);
                },
                context =>
                {
                    context.Commands.SetPipeline(scene.Pipelines.Get(_upPipeline));
                    context.Commands.PushConstants(constants with
                    {
                        SourceIndex = context.ResolveBindless(smaller).Value,
                        BaseIndex = context.ResolveBindless(downsampled).Value
                    });
                    context.Commands.Draw(3, 1, 0, 0);
                });
            result = target;
        }

        return result;
    }

    private static Vector2 CalculateTexelSize(Extent2D size) => new(1.0f / size.Width, 1.0f / size.Height);

    private static TextureDesc CreateDesc(Extent2D size) =>
        new(size.Width, size.Height, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.ShaderResource);
}
