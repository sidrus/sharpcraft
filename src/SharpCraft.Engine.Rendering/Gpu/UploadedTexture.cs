using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// A texture uploaded by <see cref="TextureUploader"/> and its sampled view.
/// </summary>
/// <param name="Texture">The texture, released by the owner.</param>
/// <param name="View">The sampled view's heap index, released by the owner.</param>
public readonly record struct UploadedTexture(TextureHandle Texture, BindlessIndex View);
