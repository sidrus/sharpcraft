using SharpCraft.Sdk;

namespace SharpCraft.Engine.Universe;

/// <summary>
/// A voxel struck by a ray: its block coordinates and the face the ray entered through.
/// </summary>
public readonly record struct VoxelHit(int X, int Y, int Z, Direction Face)
{
    /// <summary>
    /// Gets the cell touching the struck face, which is where a new block is placed.
    /// </summary>
    public (int X, int Y, int Z) Adjacent
    {
        get
        {
            var normal = Face.Normal();
            return (X + (int)normal.X, Y + (int)normal.Y, Z + (int)normal.Z);
        }
    }
}
