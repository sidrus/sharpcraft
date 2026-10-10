namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// An immutable description of a render graph's resources and passes in declaration order.
/// </summary>
/// <param name="Textures">The textures, indexed by <see cref="TextureRef.Index"/>.</param>
/// <param name="Buffers">The buffers, indexed by <see cref="BufferRef.Index"/>.</param>
/// <param name="Passes">The passes in declaration order.</param>
public sealed record GraphDescription(IReadOnlyList<GraphTexture> Textures, IReadOnlyList<GraphBuffer> Buffers, IReadOnlyList<GraphPass> Passes);
