using Microsoft.Extensions.Logging;
using SharpCraft.Sdk.Rendering;
using SharpCraft.Sdk.Resources;
using StbImageSharp;

namespace SharpCraft.Sdk.Assets;

/// <summary>
/// Utility class for loading texture data from image files.
/// </summary>
public static partial class TextureLoader
{
    /// <summary>
    /// Loads textures from an atlas image based on a mapping of names to tile indices.
    /// </summary>
    /// <param name="material">The material containing texture paths.</param>
    /// <param name="textureMapping">A dictionary mapping texture names to their index in the atlas.</param>
    /// <param name="logger">The logger that reports a missing required texture.</param>
    /// <param name="atlasSize">The number of tiles along one side of the atlas (defaults to 16).</param>
    /// <returns>An enumerable of texture names and their corresponding data.</returns>
    /// <exception cref="TextureNotFoundException">Thrown when the albedo atlas does not exist.</exception>
    public static IEnumerable<(string name, TextureData data)> LoadTexturesFromAtlas(
        Material material,
        IReadOnlyDictionary<string, int> textureMapping,
        ILogger logger,
        int atlasSize = 16)
    {
        if (!File.Exists(material.AlbedoPath))
        {
            RequiredTextureMissing(logger, material.AlbedoPath);
            throw new TextureNotFoundException(material.AlbedoPath);
        }

        return ExtractTiles(material, textureMapping, atlasSize);
    }

    private static IEnumerable<(string name, TextureData data)> ExtractTiles(
        Material material,
        IReadOnlyDictionary<string, int> textureMapping,
        int atlasSize)
    {
        var (albedoPath, normalPath, aoPath, metallicPath, roughnessPath) = material;
        var terrainImg = LoadImage(albedoPath);
        var normalImg = LoadOptionalImage(normalPath);
        var aoImg = LoadOptionalImage(aoPath);
        var metallicImg = LoadOptionalImage(metallicPath);
        var roughnessImg = LoadOptionalImage(roughnessPath);

        var tileW = terrainImg.Width / atlasSize;
        var tileH = terrainImg.Height / atlasSize;

        foreach (var (name, tileIndex) in textureMapping)
        {
            var tx = tileIndex % atlasSize;
            var ty = tileIndex / atlasSize;

            var tileData = ExtractTile(terrainImg, tx, ty, tileW, tileH);
            var normalData = normalImg is not null ? ExtractTile(normalImg, tx, ty, tileW, tileH) : null;
            var aoData = aoImg is not null ? ExtractTile(aoImg, tx, ty, tileW, tileH) : null;
            var metallicData = metallicImg is not null ? ExtractTile(metallicImg, tx, ty, tileW, tileH) : null;
            var roughnessData = roughnessImg is not null ? ExtractTile(roughnessImg, tx, ty, tileW, tileH) : null;

            yield return (name, new TextureData(
                Width: tileW,
                Height: tileH,
                Data: tileData,
                NormalData: normalData,
                AoData: aoData,
                MetallicData: metallicData,
                RoughnessData: roughnessData));
        }
    }

    private static ImageResult? LoadOptionalImage(string? path) =>
        !string.IsNullOrEmpty(path) && File.Exists(path) ? LoadImage(path) : null;

    private static ImageResult LoadImage(string path)
    {
        using var stream = File.OpenRead(path);
        return ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
    }

    private static byte[] ExtractTile(ImageResult image, int tx, int ty, int tileW, int tileH)
    {
        var tileData = new byte[tileW * tileH * 4];
        for (var y = 0; y < tileH; y++)
        {
            for (var x = 0; x < tileW; x++)
            {
                var srcIdx = ((ty * tileH + y) * image.Width + (tx * tileW + x)) * 4;
                var dstIdx = (y * tileW + x) * 4;

                tileData[dstIdx] = image.Data[srcIdx];
                tileData[dstIdx + 1] = image.Data[srcIdx + 1];
                tileData[dstIdx + 2] = image.Data[srcIdx + 2];
                tileData[dstIdx + 3] = image.Data[srcIdx + 3];
            }
        }

        return tileData;
    }
}
