using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Universe;

/// <summary>
/// The contents of a position before and after a change to the running world.
/// </summary>
public readonly record struct BlockTransition(BlockPosition Position, Block Previous, Block Current);