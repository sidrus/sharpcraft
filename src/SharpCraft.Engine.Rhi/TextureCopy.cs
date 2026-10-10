namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The row layout every buffer and texture copy uses on both backends.
/// </summary>
public static class TextureCopy
{
    /// <summary>
    /// The byte alignment of each row in a buffer.
    /// </summary>
    public const int RowPitchAlignment = 256;

    /// <summary>
    /// The byte alignment of a buffer offset that a copy into a texture starts from.
    /// </summary>
    public const int PlacementAlignment = 512;

    /// <summary>
    /// Returns the size of one texel.
    /// </summary>
    /// <param name="format">The texel format.</param>
    /// <returns>The texel size in bytes.</returns>
    public static int BytesPerPixel(Format format) => format switch
    {
        Format.R16Float => 2,
        Format.Rgba8Unorm or Format.Rgba8UnormSrgb or Format.Bgra8Unorm or Format.Rg16Float or Format.R32Float or Format.D32Float => 4,
        Format.Rgba16Float => 8,
        Format.Rgba32Float => 16,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
    };

    /// <summary>
    /// Returns the byte distance between consecutive rows in a buffer.
    /// </summary>
    /// <param name="format">The texel format.</param>
    /// <param name="width">The row width in texels.</param>
    /// <returns>The row bytes rounded up to a multiple of <see cref="RowPitchAlignment"/>.</returns>
    public static int RowPitch(Format format, int width)
    {
        var rowBytes = width * BytesPerPixel(format);
        return (rowBytes + RowPitchAlignment - 1) / RowPitchAlignment * RowPitchAlignment;
    }
}
