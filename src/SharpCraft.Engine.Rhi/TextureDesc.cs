namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Describes a 2D texture.
/// </summary>
/// <param name="Width">The width of mip 0 in texels.</param>
/// <param name="Height">The height of mip 0 in texels.</param>
/// <param name="MipLevels">The number of mip levels.</param>
/// <param name="Format">The texel format.</param>
/// <param name="Usage">The ways the texture is used.</param>
public sealed record TextureDesc(int Width, int Height, int MipLevels, Format Format, TextureUsage Usage);
