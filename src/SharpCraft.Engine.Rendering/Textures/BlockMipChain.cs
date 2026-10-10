using System.Numerics;

namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// Builds the mip chains of the block albedo, LabPBR normal, and LabPBR specular texture arrays. Every texel of mip
/// <c>m</c> is computed from its full <c>2^m</c> by <c>2^m</c> footprint in mip 0.
/// </summary>
public static class BlockMipChain
{
    private const int FirstMetalCode = 230;
    private const byte NoEmission = 255;
    private const byte MaxEmission = 254;

    private static readonly double[] _srgbToLinear = Enumerable.Range(0, 256)
        .Select(value => DecodeSrgb(value / 255.0))
        .ToArray();

    /// <summary>
    /// Calculates the number of mips down to 1 by 1 for a power-of-two size.
    /// </summary>
    /// <exception cref="ArgumentException">The size is not a power of two of at least 1.</exception>
    public static int CalculateMipCount(int size)
    {
        if (size < 1 || !BitOperations.IsPow2(size))
        {
            throw new ArgumentException($"Texture size {size} is not a power of two.", nameof(size));
        }

        return BitOperations.Log2((uint)size) + 1;
    }

    /// <summary>
    /// Builds the mip chain of sRGB albedo layers, averaging color in linear space and alpha linearly.
    /// </summary>
    /// <param name="size">The width and height of each layer, a power of two.</param>
    /// <param name="layers">The sRGB RGBA8 layers, <c>size * size * 4</c> bytes each.</param>
    /// <exception cref="ArgumentException">The size is not a power of two or a layer has the wrong length.</exception>
    public static TextureArrayData BuildAlbedo(int size, IReadOnlyList<byte[]> layers)
    {
        ValidateLayers(size, layers);
        var mips = AllocateMips(size, layers);

        VisitFootprints(size, layers.Count, footprint =>
            AverageAlbedo(layers[footprint.Layer], footprint.Offsets).CopyTo(mips[footprint.Mip], footprint.Destination));

        return new TextureArrayData(size, layers.Count, mips);
    }

    /// <summary>
    /// Builds the mip chains of LabPBR normal and specular layers, with Toksvig-adjusted smoothness.
    /// </summary>
    /// <param name="size">The width and height of each layer, a power of two.</param>
    /// <param name="normalLayers">The LabPBR <c>_n</c> layers, <c>size * size * 4</c> bytes each.</param>
    /// <param name="specularLayers">The LabPBR <c>_s</c> layers, one per normal layer.</param>
    /// <exception cref="ArgumentException">
    /// The size is not a power of two, a layer has the wrong length, or the layer counts differ.
    /// </exception>
    public static (TextureArrayData Normal, TextureArrayData Specular) BuildMaterial(
        int size,
        IReadOnlyList<byte[]> normalLayers,
        IReadOnlyList<byte[]> specularLayers)
    {
        if (normalLayers.Count != specularLayers.Count)
        {
            throw new ArgumentException(
                $"{normalLayers.Count} normal layers do not match {specularLayers.Count} specular layers.",
                nameof(specularLayers));
        }

        ValidateLayers(size, normalLayers);
        ValidateLayers(size, specularLayers);
        var normalMips = AllocateMips(size, normalLayers);
        var specularMips = AllocateMips(size, specularLayers);

        VisitFootprints(size, normalLayers.Count, footprint =>
        {
            var (normal, length) = AverageNormal(normalLayers[footprint.Layer], footprint.Offsets);
            var specularLayer = specularLayers[footprint.Layer];
            var specular = AverageSpecular(specularLayer, footprint.Offsets);
            var alphaSquared = Toksvig.AdjustAlphaSquared(AverageAlphaSquared(specularLayer, footprint.Offsets), length);
            specular[0] = ConvertToSmoothness(alphaSquared);

            normal.CopyTo(normalMips[footprint.Mip], footprint.Destination);
            specular.CopyTo(specularMips[footprint.Mip], footprint.Destination);
        });

        return (new TextureArrayData(size, normalLayers.Count, normalMips), new TextureArrayData(size, specularLayers.Count, specularMips));
    }

    private static void ValidateLayers(int size, IReadOnlyList<byte[]> layers)
    {
        CalculateMipCount(size);
        var expected = size * size * 4;
        if (layers.Any(layer => layer.Length != expected))
        {
            throw new ArgumentException($"Every layer of a {size} by {size} texture must hold {expected} bytes.", nameof(layers));
        }
    }

    private static byte[][] AllocateMips(int size, IReadOnlyList<byte[]> layers)
    {
        var mips = new byte[CalculateMipCount(size)][];
        mips[0] = layers
            .SelectMany(layer => layer)
            .ToArray();
        for (var mip = 1; mip < mips.Length; mip++)
        {
            var mipSize = size >> mip;
            mips[mip] = new byte[mipSize * mipSize * 4 * layers.Count];
        }

        return mips;
    }

    private static void VisitFootprints(int size, int layerCount, Action<TexelFootprint> visit)
    {
        var mipCount = CalculateMipCount(size);
        for (var mip = 1; mip < mipCount; mip++)
        {
            var block = 1 << mip;
            var mipSize = size >> mip;
            var offsets = new int[block * block];
            for (var layer = 0; layer < layerCount; layer++)
            {
                for (var y = 0; y < mipSize; y++)
                {
                    for (var x = 0; x < mipSize; x++)
                    {
                        for (var i = 0; i < offsets.Length; i++)
                        {
                            var sourceY = (y * block) + (i / block);
                            var sourceX = (x * block) + (i % block);
                            offsets[i] = ((sourceY * size) + sourceX) * 4;
                        }

                        var destination = ((((layer * mipSize) + y) * mipSize) + x) * 4;
                        visit(new TexelFootprint(mip, layer, offsets, destination));
                    }
                }
            }
        }
    }

    private static byte[] AverageAlbedo(byte[] source, int[] offsets)
    {
        var texel = new byte[4];
        for (var channel = 0; channel < 3; channel++)
        {
            var linear = offsets.Average(offset => _srgbToLinear[source[offset + channel]]);
            texel[channel] = ConvertToByte(EncodeSrgb(linear) * 255.0);
        }

        texel[3] = AverageChannel(source, offsets, 3);
        return texel;
    }

    private static (byte[] Texel, float Length) AverageNormal(byte[] source, int[] offsets)
    {
        var (sumX, sumY, sumZ) = (0.0, 0.0, 0.0);
        foreach (var offset in offsets)
        {
            var (x, y, z) = DecodeNormal(source[offset], source[offset + 1]);
            (sumX, sumY, sumZ) = (sumX + x, sumY + y, sumZ + z);
        }

        var (averageX, averageY, averageZ) = (sumX / offsets.Length, sumY / offsets.Length, sumZ / offsets.Length);
        var length = Math.Sqrt((averageX * averageX) + (averageY * averageY) + (averageZ * averageZ));
        var (directionX, directionY) = length > 0.0 ? (averageX / length, averageY / length) : (0.0, 0.0);
        byte[] texel =
        [
            ConvertToByte((directionX + 1.0) * 0.5 * 255.0),
            ConvertToByte((directionY + 1.0) * 0.5 * 255.0),
            AverageChannel(source, offsets, 2),
            AverageChannel(source, offsets, 3)
        ];
        return (texel, (float)length);
    }

    private static (double X, double Y, double Z) DecodeNormal(byte red, byte green)
    {
        var x = (red / 255.0 * 2.0) - 1.0;
        var y = (green / 255.0 * 2.0) - 1.0;
        var z = Math.Sqrt(Math.Max(1.0 - (x * x) - (y * y), 0.0));
        var length = Math.Sqrt((x * x) + (y * y) + (z * z));
        return (x / length, y / length, z / length);
    }

    private static byte[] AverageSpecular(byte[] source, int[] offsets) =>
        [0, SelectF0(source, offsets), AverageChannel(source, offsets, 2), AverageEmission(source, offsets)];

    private static float AverageAlphaSquared(byte[] source, int[] offsets) =>
        offsets.Average(offset =>
        {
            var roughness = 1.0f - (source[offset] / 255.0f);
            var alpha = roughness * roughness;
            return alpha * alpha;
        });

    private static byte ConvertToSmoothness(float alphaSquared) =>
        ConvertToByte((1.0f - MathF.Sqrt(MathF.Sqrt(alphaSquared))) * 255.0f);

    private static byte SelectF0(byte[] source, int[] offsets)
    {
        var values = offsets
            .Select(offset => source[offset + 1])
            .ToArray();
        if (values.All(value => value < FirstMetalCode))
        {
            return ConvertToByte(values.Average(value => value));
        }

        return values
            .GroupBy(value => value)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key)
            .First()
            .Key;
    }

    private static byte AverageEmission(byte[] source, int[] offsets)
    {
        var emission = ConvertToByte(offsets.Average(offset => source[offset + 3] == NoEmission ? 0 : source[offset + 3]));
        return emission == 0 ? NoEmission : Math.Min(emission, MaxEmission);
    }

    private static byte AverageChannel(byte[] source, int[] offsets, int channel) =>
        ConvertToByte(offsets.Average(offset => source[offset + channel]));

    private static byte ConvertToByte(double value) =>
        (byte)Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 0.0, 255.0);

    private static double DecodeSrgb(double value) =>
        value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);

    private static double EncodeSrgb(double value) =>
        value <= 0.0031308 ? value * 12.92 : (1.055 * Math.Pow(value, 1.0 / 2.4)) - 0.055;
}
