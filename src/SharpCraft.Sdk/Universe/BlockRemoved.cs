using SharpCraft.Sdk.Resources;

namespace SharpCraft.Sdk.Universe;

/// <summary>
/// Published on <see cref="WorldChannels.Blocks"/> after a block leaves the running world, including when another block replaces it.
/// </summary>
public sealed record BlockRemoved(BlockPosition Position, ResourceLocation BlockId, ChangeSource Source);