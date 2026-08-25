using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Physics.Collision;
using System.Numerics;

namespace SharpCraft.Client.Gameplay;

/// <summary>
/// Rules governing whether a block may be placed into a cell.
/// </summary>
public static class BlockPlacement
{
    /// <summary>
    /// Determines whether a block can occupy the given cell.
    /// </summary>
    /// <param name="target">The block currently in the cell.</param>
    /// <param name="player">The player's bounding box.</param>
    /// <param name="x">The cell's world X coordinate.</param>
    /// <param name="y">The cell's world Y coordinate.</param>
    /// <param name="z">The cell's world Z coordinate.</param>
    /// <returns>True when the cell is free and clear of the player; otherwise false.</returns>
    public static bool CanPlace(Block target, Aabb player, int x, int y, int z)
    {
        if (!target.IsAir && !target.IsFluid)
        {
            return false;
        }

        var cell = new Aabb(new Vector3(x, y, z), new Vector3(x + 1, y + 1, z + 1));
        return !cell.Intersects(player);
    }
}
