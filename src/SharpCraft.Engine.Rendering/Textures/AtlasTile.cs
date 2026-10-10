namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// The texels one texture occupies in an atlas layer.
/// </summary>
/// <param name="X">The left edge in texels.</param>
/// <param name="Y">The top edge in texels.</param>
/// <param name="Width">The texture width in texels.</param>
/// <param name="Height">The texture height in texels.</param>
/// <param name="AtlasWidth">The atlas row width in texels.</param>
internal readonly record struct AtlasTile(int X, int Y, int Width, int Height, int AtlasWidth);
