namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// One RGBA8 atlas layer that fills tiles without a source map with a constant texel.
/// </summary>
/// <param name="texelCount">The atlas area in texels.</param>
/// <param name="fill">The RGBA texel written where a texture has no map for this layer.</param>
internal sealed class AtlasLayer(int texelCount, byte[] fill)
{
    /// <summary>
    /// The layer's RGBA8 texels.
    /// </summary>
    public byte[] Pixels { get; } = new byte[texelCount * 4];

    /// <summary>
    /// Writes a texture's map into its tile, or the fill texel when the map is absent.
    /// </summary>
    /// <param name="tile">The tile.</param>
    /// <param name="source">The texture's RGBA8 map, or null.</param>
    public void Write(AtlasTile tile, byte[]? source)
    {
        var texel = source ?? fill;
        for (var y = 0; y < tile.Height; y++)
        {
            for (var x = 0; x < tile.Width; x++)
            {
                var sourceIndex = source is null ? 0 : ((y * tile.Width) + x) * 4;
                var destinationIndex = (((tile.Y + y) * tile.AtlasWidth) + tile.X + x) * 4;

                if (sourceIndex + 3 < texel.Length && destinationIndex + 3 < Pixels.Length)
                {
                    texel.AsSpan(sourceIndex, 4).CopyTo(Pixels.AsSpan(destinationIndex, 4));
                }
            }
        }
    }
}
