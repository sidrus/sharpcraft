using SharpCraft.Engine.Rendering.SkyVisibility;

namespace SharpCraft.Engine.Rendering.Tests.SkyVisibility;

/// <summary>
/// Decodes occupancy bits laid out as (y * sizeZ + z) * sizeX + x into the cells they set.
/// </summary>
public static class OccupancyCells
{
    /// <summary>
    /// Returns every set cell of <paramref name="words"/>, in bit order.
    /// </summary>
    public static IReadOnlyList<GridPosition> DecodeCells(ReadOnlySpan<uint> words, int sizeX, int sizeZ)
    {
        var cells = new List<GridPosition>();
        for (var bit = 0; bit < words.Length * 32; bit++)
        {
            if ((words[bit >> 5] & (1u << (bit & 31))) == 0)
            {
                continue;
            }

            var x = bit % sizeX;
            var z = bit / sizeX % sizeZ;
            var y = bit / (sizeX * sizeZ);
            cells.Add(new GridPosition(x, y, z));
        }

        return cells;
    }
}
