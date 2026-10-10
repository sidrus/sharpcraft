using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Temporal;

/// <summary>
/// The resolution the scene renders at before temporal upsampling to the output resolution.
/// </summary>
public static class RenderResolution
{
    /// <summary>The smallest render scale, below which a requested scale is clamped.</summary>
    public const float MinScale = 0.5f;

    /// <summary>
    /// Returns the output size times the render scale clamped to [<see cref="MinScale"/>, 1], rounded per axis and at least 1, treating NaN as 1.
    /// </summary>
    /// <param name="outputWidth">The output width in pixels.</param>
    /// <param name="outputHeight">The output height in pixels.</param>
    /// <param name="renderScale">The requested fraction of the output resolution.</param>
    public static Extent2D Calculate(int outputWidth, int outputHeight, float renderScale)
    {
        var scale = float.IsNaN(renderScale) ? 1f : Math.Clamp(renderScale, MinScale, 1f);
        return new Extent2D(ScaleAxis(outputWidth, scale), ScaleAxis(outputHeight, scale));
    }

    private static int ScaleAxis(int axis, float scale) => Math.Max(1, (int)MathF.Round(axis * scale));
}
