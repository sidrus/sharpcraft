using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// A depth image of sky with a wall over every column from <see cref="WallStart"/> on, the scene <c>HiZTraceTests</c> trace across.
/// </summary>
/// <param name="Size">The image size.</param>
/// <param name="WallStart">The first wall column.</param>
/// <param name="Near">The near distance of the reversed-Z infinite projection.</param>
/// <param name="WallDistance">The wall's view distance in meters.</param>
/// <param name="RowUv">The screen v of the row the rays run along, at a texel center.</param>
public sealed record HiZWallScene(Extent2D Size, int WallStart, float Near, float WallDistance, float RowUv)
{
    /// <summary>
    /// The wall's reversed-Z depth.
    /// </summary>
    public float WallDepth => Near / WallDistance;

    /// <summary>
    /// Returns the image's texels in row-major order.
    /// </summary>
    public float[] CreateDepths()
    {
        var depths = new float[Size.Width * Size.Height];
        for (var y = 0; y < Size.Height; y++)
        {
            Array.Fill(depths, WallDepth, (y * Size.Width) + WallStart, Size.Width - WallStart);
        }

        return depths;
    }
}
