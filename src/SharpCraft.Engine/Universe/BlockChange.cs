using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Universe;

/// <summary>
/// One edit to the running world. A null block clears the position to air.
/// </summary>
public readonly record struct BlockChange(BlockPosition Position, ResourceLocation? PlacedBlockId, ChangeSource Source);