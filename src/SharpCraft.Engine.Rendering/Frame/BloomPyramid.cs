using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The level sizes and upsample weights of the dual-filter bloom pyramid.
/// </summary>
public static class BloomPyramid
{
    private const int MaxLevels = 6;
    private const int MinLevelSize = 4;

    /// <summary>
    /// Returns the size of each downsampled level, halving both axes of the source for at most six levels and stopping before the first level narrower or shorter than four texels.
    /// </summary>
    /// <returns>The level sizes from the largest down, empty when the source is too small for any level.</returns>
    public static IReadOnlyList<Extent2D> CalculateLevelSizes(int width, int height)
    {
        var levels = new List<Extent2D>(MaxLevels);
        for (var level = 1; level <= MaxLevels; level++)
        {
            var size = new Extent2D(width >> level, height >> level);
            if (size.Width < MinLevelSize || size.Height < MinLevelSize)
            {
                break;
            }

            levels.Add(size);
        }

        return levels;
    }

    /// <summary>
    /// Returns the weight with which the upsample into <paramref name="destinationLevel"/> lerps that level's downsample toward the tent of the next smaller level, so every level weighs equally in level 0.
    /// </summary>
    public static float CalculateUpsampleWeight(int levelCount, int destinationLevel)
    {
        var accumulated = levelCount - destinationLevel - 1;
        return accumulated / (accumulated + 1.0f);
    }
}
