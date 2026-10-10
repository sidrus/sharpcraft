using System.Numerics;

namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A color attachment for one rendering scope.
/// </summary>
/// <param name="Texture">The render target.</param>
/// <param name="Load">What happens to the contents when rendering begins.</param>
/// <param name="Store">What happens to the contents when rendering ends.</param>
/// <param name="ClearColor">The clear value used when <paramref name="Load"/> is <see cref="LoadOp.Clear"/>.</param>
public sealed record ColorAttachment(TextureHandle Texture, LoadOp Load, StoreOp Store, Vector4 ClearColor);
