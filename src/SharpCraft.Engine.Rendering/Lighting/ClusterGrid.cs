using System.Numerics;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// Divides the view into screen tiles, with row 0 at the top, and exponential view-space depth slices.
/// </summary>
public static class ClusterGrid
{
    /// <summary>
    /// The number of tile columns.
    /// </summary>
    public const int TilesX = 16;

    /// <summary>
    /// The number of tile rows.
    /// </summary>
    public const int TilesY = 9;

    /// <summary>
    /// The number of depth slices.
    /// </summary>
    public const int Slices = 24;

    /// <summary>
    /// The number of clusters.
    /// </summary>
    public const int ClusterCount = TilesX * TilesY * Slices;

    /// <summary>
    /// The view-space depth where the first slice starts.
    /// </summary>
    public const float NearDepth = 0.1f;

    /// <summary>
    /// The view-space depth where the last slice ends.
    /// </summary>
    public const float FarDepth = 400f;

    /// <summary>
    /// The most lights culled per frame.
    /// </summary>
    public const int MaxLights = 256;

    /// <summary>
    /// The most lights one cluster holds.
    /// </summary>
    public const int MaxLightsPerCluster = 100;

    /// <summary>
    /// Returns the depth slice of a view-space Z, clamped to the grid.
    /// </summary>
    public static int FindSlice(float viewZ)
    {
        var depth = MathF.Max(-viewZ, NearDepth);
        var slice = MathF.Floor(MathF.Log(depth / NearDepth) / MathF.Log(FarDepth / NearDepth) * Slices);
        return (int)Math.Clamp(slice, 0f, Slices - 1);
    }

    /// <summary>
    /// Returns the cluster index of a top-left-origin pixel at a view-space Z.
    /// </summary>
    public static int FindClusterIndex(Vector2 pixel, float viewZ, Extent2D screenSize)
    {
        var tileSize = new Vector2(screenSize.Width, screenSize.Height) / new Vector2(TilesX, TilesY);
        var tile = pixel / tileSize;
        var x = (int)Math.Clamp(MathF.Floor(tile.X), 0f, TilesX - 1);
        var y = (int)Math.Clamp(MathF.Floor(tile.Y), 0f, TilesY - 1);
        return x + (y * TilesX) + (FindSlice(viewZ) * TilesX * TilesY);
    }

    /// <summary>
    /// Returns the view-space bounds of a cluster for a symmetric perspective projection.
    /// </summary>
    /// <param name="index">The cluster index.</param>
    /// <param name="tanHalfFov">The tangents of the horizontal and vertical half fields of view, <c>(1 / M11, 1 / M22)</c> of the projection.</param>
    public static ClusterBounds CalculateBounds(int index, Vector2 tanHalfFov)
    {
        var x = index % TilesX;
        var y = index / TilesX % TilesY;
        var slice = index / (TilesX * TilesY);
        var topLeft = CreateTileRay(x, y, tanHalfFov);
        var bottomRight = CreateTileRay(x + 1, y + 1, tanHalfFov);
        var near = CalculateSliceStartDepth(slice);
        var far = CalculateSliceStartDepth(slice + 1);
        var min = Vector3.Min(Vector3.Min(topLeft * near, topLeft * far), Vector3.Min(bottomRight * near, bottomRight * far));
        var max = Vector3.Max(Vector3.Max(topLeft * near, topLeft * far), Vector3.Max(bottomRight * near, bottomRight * far));
        return new ClusterBounds(min, max);
    }

    private static Vector3 CreateTileRay(int x, int y, Vector2 tanHalfFov) =>
        new(((2f * x / TilesX) - 1f) * tanHalfFov.X, (1f - (2f * y / TilesY)) * tanHalfFov.Y, -1f);

    private static float CalculateSliceStartDepth(int slice) => NearDepth * MathF.Pow(FarDepth / NearDepth, slice / (float)Slices);
}
