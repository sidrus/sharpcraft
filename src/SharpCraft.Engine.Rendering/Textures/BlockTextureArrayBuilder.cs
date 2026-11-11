namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// Builds the block texture arrays from decoded block materials.
/// </summary>
public static class BlockTextureArrayBuilder
{
    /// <summary>
    /// Builds the three mipmapped arrays, with layer <c>i</c> holding the <c>i</c>-th material. The arrays take the
    /// largest material size, and smaller materials are upscaled nearest-neighbor.
    /// </summary>
    /// <exception cref="ArgumentException">The list is empty or names a material twice.</exception>
    public static BlockTextureArrays Build(IReadOnlyList<KeyValuePair<ResourceLocation, BlockMaterialImages>> materials)
    {
        if (materials.Count == 0)
        {
            throw new ArgumentException("At least one block material is required.", nameof(materials));
        }

        var size = materials.Max(material => material.Value.Size);
        var images = materials
            .Select(material => Upscale(material.Value, size))
            .ToList();
        var albedo = BlockMipChain.BuildAlbedo(size, images.ConvertAll(image => image.Albedo));
        var (normal, specular) = BlockMipChain.BuildMaterial(
            size,
            images.ConvertAll(image => image.Normal),
            images.ConvertAll(image => image.Specular));
        var layers = materials
            .Select((material, layer) => (material.Key, new BlockTextureLayer(layer, material.Value.TilesVertically)))
            .ToDictionary();

        return new BlockTextureArrays(albedo, normal, specular, layers);
    }

    private static BlockMaterialImages Upscale(BlockMaterialImages images, int size)
    {
        if (images.Size == size)
        {
            return images;
        }

        var factor = size / images.Size;
        return new BlockMaterialImages(size, Replicate(images.Albedo), Replicate(images.Normal), Replicate(images.Specular));

        byte[] Replicate(byte[] texels)
        {
            var result = new byte[size * size * 4];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var source = (((y / factor) * images.Size) + (x / factor)) * 4;
                    texels.AsSpan(source, 4).CopyTo(result.AsSpan(((y * size) + x) * 4));
                }
            }

            return result;
        }
    }
}
