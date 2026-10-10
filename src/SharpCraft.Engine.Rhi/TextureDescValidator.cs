namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Rejects texture descriptions that no backend can create.
/// </summary>
public static class TextureDescValidator
{
    /// <summary>
    /// Throws when the description combines a usage with a format that cannot carry it.
    /// </summary>
    /// <param name="desc">The texture description.</param>
    /// <exception cref="ArgumentException">The usage includes <see cref="TextureUsage.DepthStencil"/> and the format is not <see cref="Format.D32Float"/>.</exception>
    public static void Validate(TextureDesc desc)
    {
        if (desc.Usage.HasFlag(TextureUsage.DepthStencil) && desc.Format != Format.D32Float)
        {
            throw new ArgumentException($"Only {Format.D32Float} textures may be depth attachments, not {desc.Format}.", nameof(desc));
        }
    }
}
