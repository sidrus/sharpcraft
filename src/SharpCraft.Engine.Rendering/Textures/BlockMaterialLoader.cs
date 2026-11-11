using SharpCraft.Engine.Rendering.Gpu;
using StbImageSharp;

namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// Decodes the PNGs of a <see cref="BlockMaterial"/> into <see cref="BlockMaterialImages"/>.
/// </summary>
public static class BlockMaterialLoader
{
    /// <summary>
    /// Decodes the material's albedo and its optional normal and specular maps as RGBA8, and carries whether it tiles vertically.
    /// </summary>
    /// <exception cref="FileNotFoundException">A named file does not exist.</exception>
    /// <exception cref="ArgumentException">The images break the rules of <see cref="BlockMaterialImages.Create"/>.</exception>
    public static BlockMaterialImages Load(BlockMaterial material) =>
        BlockMaterialImages.Create(
            LoadImage(material.AlbedoPath),
            LoadOptionalImage(material.NormalPath),
            LoadOptionalImage(material.SpecularPath)) with
        {
            TilesVertically = material.TilesVertically
        };

    private static RgbaImage? LoadOptionalImage(string? path) => path is null ? null : LoadImage(path);

    private static RgbaImage LoadImage(string path)
    {
        using var stream = File.OpenRead(path);
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        return new RgbaImage(image.Width, image.Height, image.Data);
    }
}
