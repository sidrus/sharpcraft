using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Rendering.TestSupport;

/// <summary>
/// Converts read-back texel bytes into red, green, blue, alpha values.
/// </summary>
public static class TexelDecoder
{
    /// <summary>
    /// Decodes one texel. Float formats return their values, 8-bit formats return normalized values, and depth returns the depth in red with opaque alpha.
    /// </summary>
    /// <param name="texel">The texel's bytes.</param>
    /// <param name="format">The texel format.</param>
    /// <returns>The channels in red, green, blue, alpha order.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The format has no color texel layout.</exception>
    public static Vector4 Decode(ReadOnlySpan<byte> texel, Format format) => format switch
    {
        Format.Rgba8Unorm or Format.Rgba8UnormSrgb => new Vector4(texel[0], texel[1], texel[2], texel[3]) / byte.MaxValue,
        Format.Bgra8Unorm => new Vector4(texel[2], texel[1], texel[0], texel[3]) / byte.MaxValue,
        Format.Rgba16Float => DecodeHalves(MemoryMarshal.Cast<byte, Half>(texel)),
        Format.Rgba32Float => new Vector4(MemoryMarshal.Cast<byte, float>(texel)),
        Format.D32Float => new Vector4(MemoryMarshal.Read<float>(texel), 0f, 0f, 1f),
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
    };

    private static Vector4 DecodeHalves(ReadOnlySpan<Half> channels) =>
        new((float)channels[0], (float)channels[1], (float)channels[2], (float)channels[3]);
}
