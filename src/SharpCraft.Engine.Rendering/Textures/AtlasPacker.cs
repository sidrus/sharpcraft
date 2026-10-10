namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// Packs block textures into a square grid of tiles, the one CPU atlas packer both renderers upload.
/// </summary>
public static class AtlasPacker
{
    private static readonly byte[] _transparent = [0, 0, 0, 0];
    private static readonly byte[] _flatNormal = [128, 128, 255, 255];
    private static readonly byte[] _white = [255, 255, 255, 255];
    private static readonly byte[] _black = [0, 0, 0, 255];

    /// <summary>
    /// Packs every texture and its material maps into one atlas.
    /// </summary>
    /// <param name="textures">The textures by resource location, at least one.</param>
    /// <returns>The packed layers and the UV rectangle of each texture.</returns>
    public static PackedAtlas Pack(IReadOnlyList<KeyValuePair<ResourceLocation, TextureData>> textures)
    {
        var tileWidth = textures.Max(texture => texture.Value.Width);
        var tileHeight = textures.Max(texture => texture.Value.Height);
        var tilesPerRow = (int)Math.Ceiling(Math.Sqrt(textures.Count));
        var width = tilesPerRow * tileWidth;
        var height = (int)Math.Ceiling((float)textures.Count / tilesPerRow) * tileHeight;

        var diffuse = new AtlasLayer(width * height, _transparent);
        var normal = new AtlasLayer(width * height, _flatNormal);
        var ao = new AtlasLayer(width * height, _white);
        var specular = new AtlasLayer(width * height, _black);
        var metallic = new AtlasLayer(width * height, _black);
        var roughness = new AtlasLayer(width * height, _white);
        var uvs = new Dictionary<ResourceLocation, (float U, float V, float Width, float Height)>();

        for (var i = 0; i < textures.Count; i++)
        {
            var (location, data) = textures[i];
            var tile = new AtlasTile(i % tilesPerRow * tileWidth, i / tilesPerRow * tileHeight, data.Width, data.Height, width);

            diffuse.Write(tile, data.Data);
            normal.Write(tile, data.NormalData);
            ao.Write(tile, data.AoData);
            specular.Write(tile, data.SpecularData);
            metallic.Write(tile, data.MetallicData);
            roughness.Write(tile, data.RoughnessData);

            uvs[location] = (
                (float)tile.X / width,
                (float)tile.Y / height,
                (float)data.Width / width,
                (float)data.Height / height);
        }

        return new PackedAtlas
        {
            Width = width,
            Height = height,
            Diffuse = diffuse.Pixels,
            Normal = normal.Pixels,
            Ao = ao.Pixels,
            Specular = specular.Pixels,
            Metallic = metallic.Pixels,
            Roughness = roughness.Pixels,
            Uvs = uvs
        };
    }
}
