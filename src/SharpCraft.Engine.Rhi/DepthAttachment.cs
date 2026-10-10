namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The depth attachment of one rendering scope.
/// </summary>
/// <param name="Texture">A texture created with <see cref="TextureUsage.DepthStencil"/>.</param>
/// <param name="Load">What happens to the contents when rendering begins.</param>
/// <param name="Store">What happens to the contents when rendering ends.</param>
/// <param name="ClearDepth">The clear value used when <paramref name="Load"/> is <see cref="LoadOp.Clear"/>.</param>
/// <param name="ReadOnly">Whether the texture is in <see cref="TextureLayout.DepthStencilRead"/> and only depth-tested against.</param>
/// <param name="Layer">The layer of mip 0 that rendering binds.</param>
public sealed record DepthAttachment(TextureHandle Texture, LoadOp Load, StoreOp Store, float ClearDepth, bool ReadOnly, int Layer = 0);
