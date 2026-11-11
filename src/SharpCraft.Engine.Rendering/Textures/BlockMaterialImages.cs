using System.Numerics;
using SharpCraft.Engine.Rendering.Gpu;

namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// The decoded RGBA8 albedo, LabPBR normal, and LabPBR specular images of one block material, all of one size.
/// </summary>
/// <param name="Size">The width and height of every image, a power of two.</param>
/// <param name="Albedo">The sRGB albedo texels.</param>
/// <param name="Normal">The LabPBR <c>_n</c> texels.</param>
/// <param name="Specular">The LabPBR <c>_s</c> texels.</param>
public sealed record BlockMaterialImages(int Size, byte[] Albedo, byte[] Normal, byte[] Specular)
{
    private static readonly byte[] _flatNormal = [128, 128, 255, 255];
    private static readonly byte[] _defaultSpecular = [77, 10, 0, 255];

    /// <summary>
    /// Whether the material's bottom row continues into its top row, true by default.
    /// </summary>
    public bool TilesVertically { get; init; } = true;

    /// <summary>
    /// Creates the images of a material, filling a missing normal map with the flat normal and a missing specular map
    /// with a dielectric of perceptual roughness 0.7 and no emission.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The albedo is not a square power of two, or a map differs from it in size.
    /// </exception>
    public static BlockMaterialImages Create(RgbaImage albedo, RgbaImage? normal, RgbaImage? specular)
    {
        if (albedo.Width != albedo.Height || !BitOperations.IsPow2(albedo.Width))
        {
            throw new ArgumentException(
                $"The albedo is {albedo.Width} by {albedo.Height}, not a square power of two.",
                nameof(albedo));
        }

        var size = albedo.Width;
        return new BlockMaterialImages(
            size,
            albedo.Pixels,
            SelectPixels(normal, size, _flatNormal, nameof(normal)),
            SelectPixels(specular, size, _defaultSpecular, nameof(specular)));
    }

    private static byte[] SelectPixels(RgbaImage? map, int size, byte[] fill, string name)
    {
        if (map is null)
        {
            return Enumerable.Repeat(fill, size * size)
                .SelectMany(texel => texel)
                .ToArray();
        }

        if (map.Width != size || map.Height != size)
        {
            throw new ArgumentException($"The {name} map is {map.Width} by {map.Height}, not {size} by {size}.", name);
        }

        return map.Pixels;
    }
}
