using SharpCraft.Sdk.Resources;

namespace SharpCraft.Sdk.Universe;

/// <summary>
/// Published on <see cref="WorldChannels.Blocks"/> after a block appears in the running world.
/// </summary>
public sealed record BlockPlaced(BlockPosition Position, ResourceLocation BlockId, ChangeSource Source);