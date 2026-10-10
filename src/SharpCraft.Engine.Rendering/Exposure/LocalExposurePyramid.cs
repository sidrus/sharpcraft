using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Exposure;

/// <summary>
/// Sizes the local exposure log-luminance pyramid and picks the level the output pass reads as each pixel's region.
/// </summary>
public static class LocalExposurePyramid
{
    private const int RegionLevelOffset = 6;

    /// <summary>
    /// Returns the size of every level, from the half-resolution base down to the first 1 by 1 level.
    /// </summary>
    public static IReadOnlyList<Extent2D> CalculateLevelSizes(int width, int height)
    {
        var level = new Extent2D(Math.Max(1, width / 2), Math.Max(1, height / 2));
        List<Extent2D> levels = [level];
        while (level.Width > 1 || level.Height > 1)
        {
            level = new Extent2D(Math.Max(1, level.Width / 2), Math.Max(1, level.Height / 2));
            levels.Add(level);
        }

        return levels;
    }

    /// <summary>
    /// Returns the level whose texels average each pixel's region, six levels above the last.
    /// </summary>
    public static int FindRegionLevel(int levelCount) => Math.Max(0, levelCount - 1 - RegionLevelOffset);
}
