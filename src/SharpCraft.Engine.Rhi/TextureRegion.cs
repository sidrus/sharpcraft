namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A rectangle of texels within one mip of one layer of a texture.
/// </summary>
/// <param name="MipLevel">The mip level.</param>
/// <param name="X">The left edge in texels.</param>
/// <param name="Y">The top edge in texels.</param>
/// <param name="Width">The width in texels.</param>
/// <param name="Height">The height in texels.</param>
/// <param name="Layer">The layer.</param>
public readonly record struct TextureRegion(int MipLevel, int X, int Y, int Width, int Height, int Layer = 0);
