namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Rejects texture views that no backend can create.
/// </summary>
public static class TextureViewDescValidator
{
    /// <summary>
    /// Throws when a shader resource view does not fit its texture.
    /// </summary>
    /// <param name="texture">The texture description.</param>
    /// <param name="view">The view description.</param>
    /// <exception cref="ArgumentOutOfRangeException">The view's mips or layers lie outside the texture.</exception>
    /// <exception cref="ArgumentException">A 2D view targets a texture with several layers, or a cube view does not cover all six layers of a cube texture.</exception>
    public static void ValidateShaderResource(TextureDesc texture, TextureViewDesc view)
    {
        ValidateRanges(texture, view);

        if (view.Dimension == TextureViewDimension.Cube
            && (texture.Dimension != TextureDimension.Cube || view.FirstLayer != 0 || view.LayerCount != TextureDescValidator.CubeFaces))
        {
            throw new ArgumentException($"A cube view covers all {TextureDescValidator.CubeFaces} layers of a cube texture.", nameof(view));
        }
    }

    /// <summary>
    /// Throws when an unordered-access view does not fit its texture.
    /// </summary>
    /// <param name="texture">The texture description.</param>
    /// <param name="view">The view description.</param>
    /// <exception cref="ArgumentOutOfRangeException">The view's mips or layers lie outside the texture.</exception>
    /// <exception cref="ArgumentException">The view is a cube, spans several mips, or is a 2D view of a texture with several layers.</exception>
    public static void ValidateUnorderedAccess(TextureDesc texture, TextureViewDesc view)
    {
        ValidateRanges(texture, view);

        if (view.Dimension == TextureViewDimension.Cube)
        {
            throw new ArgumentException("An unordered-access view cannot be a cube.", nameof(view));
        }

        if (view.MipCount != 1)
        {
            throw new ArgumentException($"An unordered-access view covers one mip, not {view.MipCount}.", nameof(view));
        }
    }

    private static void ValidateRanges(TextureDesc texture, TextureViewDesc view)
    {
        if (view.MostDetailedMip < 0 || view.MipCount < 1 || view.MostDetailedMip + view.MipCount > texture.MipLevels)
        {
            throw new ArgumentOutOfRangeException(nameof(view), $"Mips {view.MostDetailedMip} to {view.MostDetailedMip + view.MipCount - 1} lie outside a texture of {texture.MipLevels}.");
        }

        if (view.FirstLayer < 0 || view.LayerCount < 1 || view.FirstLayer + view.LayerCount > texture.ArrayLayers)
        {
            throw new ArgumentOutOfRangeException(nameof(view), $"Layers {view.FirstLayer} to {view.FirstLayer + view.LayerCount - 1} lie outside a texture of {texture.ArrayLayers}.");
        }

        if (view.Dimension == TextureViewDimension.Texture2D && (view.LayerCount != 1 || texture.ArrayLayers != 1))
        {
            throw new ArgumentException($"A 2D view covers the one layer of a single-layer texture, not {view.LayerCount} of {texture.ArrayLayers}.", nameof(view));
        }
    }
}
