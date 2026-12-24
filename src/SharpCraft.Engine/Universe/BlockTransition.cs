using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Universe;

/// <summary>
/// The contents of a position before and after a change to the running world, and who made the change.
/// </summary>
public readonly record struct BlockTransition(BlockPosition Position, Block Previous, Block Current)
{
    /// <summary>
    /// Gets who made the change.
    /// </summary>
    public required ChangeSource Source
    {
        get; init;
    }
}