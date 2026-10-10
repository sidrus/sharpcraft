namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Describes a 2D texture, a 2D texture array, or a cube texture.
/// </summary>
/// <param name="Width">The width of mip 0 in texels.</param>
/// <param name="Height">The height of mip 0 in texels.</param>
/// <param name="MipLevels">The number of mip levels.</param>
/// <param name="Format">The texel format.</param>
/// <param name="Usage">The ways the texture is used.</param>
/// <param name="Dimension">The shape of the texture's layers.</param>
/// <param name="ArrayLayers">The number of layers, which is 6 for a cube.</param>
public sealed record TextureDesc(
    int Width,
    int Height,
    int MipLevels,
    Format Format,
    TextureUsage Usage,
    TextureDimension Dimension = TextureDimension.Texture2D,
    int ArrayLayers = 1);
