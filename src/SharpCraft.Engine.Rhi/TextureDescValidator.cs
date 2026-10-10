namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Rejects texture descriptions that no backend can create.
/// </summary>
public static class TextureDescValidator
{
    /// <summary>
    /// The number of layers in a cube texture.
    /// </summary>
    public const int CubeFaces = 6;

    /// <summary>
    /// Throws when the description has no layers, is a malformed cube, or combines a usage with a format or layer count that cannot carry it.
    /// </summary>
    /// <param name="desc">The texture description.</param>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="TextureDesc.ArrayLayers"/> is below 1.</exception>
    /// <exception cref="ArgumentException">The usage includes <see cref="TextureUsage.DepthStencil"/> and the format is not <see cref="Format.D32Float"/>, a cube is not square or lacks six layers, or a render target has more than one layer.</exception>
    public static void Validate(TextureDesc desc)
    {
        if (desc.ArrayLayers < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(desc), desc.ArrayLayers, "A texture needs at least one layer.");
        }

        if (desc.Usage.HasFlag(TextureUsage.DepthStencil) && desc.Format != Format.D32Float)
        {
            throw new ArgumentException($"Only {Format.D32Float} textures may be depth attachments, not {desc.Format}.", nameof(desc));
        }

        if (desc.Dimension == TextureDimension.Cube && (desc.ArrayLayers != CubeFaces || desc.Width != desc.Height))
        {
            throw new ArgumentException($"A cube needs {CubeFaces} square layers, not {desc.ArrayLayers} of {desc.Width}x{desc.Height}.", nameof(desc));
        }

        if (desc.Usage.HasFlag(TextureUsage.RenderTarget) && desc.ArrayLayers > 1)
        {
            throw new ArgumentException($"A render target has one layer, not {desc.ArrayLayers}.", nameof(desc));
        }
    }
}
