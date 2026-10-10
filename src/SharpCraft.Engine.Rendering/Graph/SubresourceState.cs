namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// The tracked state of one mip of one texture layer, or of one buffer, between passes.
/// </summary>
/// <param name="Producer">The last write, layout transition, or initial state, which an unsynchronized reader waits on.</param>
/// <param name="Readers">The union of the reads made visible since the producer, empty when sync and access are none.</param>
internal readonly record struct SubresourceState(TextureAccess Producer, TextureAccess Readers);
