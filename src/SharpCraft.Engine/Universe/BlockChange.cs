using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Universe;

internal readonly record struct BlockChange(BlockPosition Position, ResourceLocation? PlacedBlockId);