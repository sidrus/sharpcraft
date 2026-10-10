using System.Numerics;

namespace SharpCraft.Engine.Rendering.SkyVisibility;

/// <summary>
/// The layout of the camera-centered occupancy clipmap.
/// </summary>
public static class OccupancyClipmapLayout
{
    /// <summary>
    /// The number of levels.
    /// </summary>
    public const int LevelCount = 3;

    /// <summary>
    /// The cells per axis of each level.
    /// </summary>
    public const int LevelSize = 64;

    /// <summary>
    /// The 32-bit words of each level.
    /// </summary>
    public const int WordsPerLevel = 8192;

    /// <summary>
    /// The bytes of each level.
    /// </summary>
    public const int BytesPerLevel = 32768;

    /// <summary>
    /// The cells each level's origin snaps to per axis.
    /// </summary>
    public const int SnapCells = 8;

    /// <summary>
    /// The world's height in blocks.
    /// </summary>
    public const int WorldHeight = 256;

    /// <summary>
    /// The horizontal size of a chunk in blocks.
    /// </summary>
    public const int ChunkSize = 16;

    /// <summary>
    /// Returns the blocks per axis of a cell in <paramref name="level"/>.
    /// </summary>
    public static int CalculateCellSize(int level) => 1 << level;

    /// <summary>
    /// Returns the minimum corner, in world blocks, of <paramref name="level"/> centered on <paramref name="cameraPosition"/>.
    /// </summary>
    public static GridPosition CalculateOrigin(int level, Vector3 cameraPosition)
    {
        var cellSize = CalculateCellSize(level);
        var y = Math.Clamp(SnapAxis(cameraPosition.Y, cellSize), 0, WorldHeight - (LevelSize * cellSize));
        return new GridPosition(SnapAxis(cameraPosition.X, cellSize), y, SnapAxis(cameraPosition.Z, cellSize));
    }

    /// <summary>
    /// Returns the bit index of cell (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) inside a level.
    /// </summary>
    public static int FindBitIndex(int x, int y, int z) => (((y * LevelSize) + z) * LevelSize) + x;

    private static int SnapAxis(float coordinate, int cellSize)
    {
        var cell = (int)MathF.Floor(coordinate / cellSize);
        var snapped = (int)Math.Floor(cell / (double)SnapCells) * SnapCells;
        return (snapped - (LevelSize / 2)) * cellSize;
    }
}
