using SharpCraft.Sdk;
using SharpCraft.Sdk.Universe;
using System.Numerics;

namespace SharpCraft.Engine.Universe;

/// <summary>
/// Traverses the voxel grid along a ray to find the first block it strikes.
/// </summary>
public static class VoxelRaycast
{
    /// <summary>
    /// Finds the first non-air, non-fluid block along a ray.
    /// </summary>
    /// <param name="world">The world to trace against.</param>
    /// <param name="origin">The world-space start of the ray.</param>
    /// <param name="direction">The ray direction; need not be normalized.</param>
    /// <param name="maxDistance">How far along the ray to search, in blocks.</param>
    /// <param name="hit">The struck voxel when one is found.</param>
    /// <returns>True when a block was struck within range; otherwise false.</returns>
    public static bool TryHit(IWorld world, Vector3 origin, Vector3 direction, float maxDistance, out VoxelHit hit)
    {
        hit = default;

        if (direction.LengthSquared() <= 0f)
        {
            return false;
        }

        var ray = Vector3.Normalize(direction);
        var x = (int)MathF.Floor(origin.X);
        var y = (int)MathF.Floor(origin.Y);
        var z = (int)MathF.Floor(origin.Z);

        var stepX = Math.Sign(ray.X);
        var stepY = Math.Sign(ray.Y);
        var stepZ = Math.Sign(ray.Z);

        var deltaX = stepX == 0 ? float.PositiveInfinity : MathF.Abs(1f / ray.X);
        var deltaY = stepY == 0 ? float.PositiveInfinity : MathF.Abs(1f / ray.Y);
        var deltaZ = stepZ == 0 ? float.PositiveInfinity : MathF.Abs(1f / ray.Z);

        var nextX = BoundaryDistance(stepX, x, origin.X, ray.X);
        var nextY = BoundaryDistance(stepY, y, origin.Y, ray.Y);
        var nextZ = BoundaryDistance(stepZ, z, origin.Z, ray.Z);

        var face = Direction.Up;
        var distance = 0f;

        while (distance <= maxDistance)
        {
            var block = world.GetBlock(x, y, z);
            if (!block.IsAir && !block.IsFluid)
            {
                hit = new VoxelHit(x, y, z, face);
                return true;
            }

            if (nextX < nextY && nextX < nextZ)
            {
                x += stepX;
                distance = nextX;
                nextX += deltaX;
                face = stepX > 0 ? Direction.West : Direction.East;
            }
            else if (nextY < nextZ)
            {
                y += stepY;
                distance = nextY;
                nextY += deltaY;
                face = stepY > 0 ? Direction.Down : Direction.Up;
            }
            else
            {
                z += stepZ;
                distance = nextZ;
                nextZ += deltaZ;
                face = stepZ > 0 ? Direction.North : Direction.South;
            }
        }

        return false;
    }

    private static float BoundaryDistance(int step, int cell, float origin, float ray) => step switch
    {
        > 0 => (cell + 1 - origin) / ray,
        < 0 => (cell - origin) / ray,
        _ => float.PositiveInfinity
    };
}
