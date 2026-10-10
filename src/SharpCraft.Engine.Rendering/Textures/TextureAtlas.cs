namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// A dynamic texture atlas that aggregates textures from the asset registry.
/// </summary>
public sealed class TextureAtlas(GL gl, IRegistry<TextureData> assets) : IDisposable, IAtlasUvs
{
    private PackedAtlas? _packed;
    private Texture2D? _diffuseAtlas;
    private Texture2D? _normalAtlas;
    private Texture2D? _aoAtlas;
    private Texture2D? _specularAtlas;
    private Texture2D? _metallicAtlas;
    private Texture2D? _roughnessAtlas;

    /// <summary>
    /// Gets the diffuse atlas texture id for GUI drawing, or zero before the atlas is built.
    /// </summary>
    public nint DiffuseTextureId => _diffuseAtlas is { } texture ? (nint)texture.Handle : 0;

    public void Build()
    {
        var textures = assets.All.ToList();
        if (textures.Count == 0)
        {
            return;
        }

        var packed = AtlasPacker.Pack(textures);

        DisposeTextures();

        _packed = packed;
        _diffuseAtlas = new Texture2D(gl, packed.Width, packed.Height, packed.Diffuse, InternalFormat.SrgbAlpha);
        _normalAtlas = new Texture2D(gl, packed.Width, packed.Height, packed.Normal);
        _aoAtlas = new Texture2D(gl, packed.Width, packed.Height, packed.Ao);
        _specularAtlas = new Texture2D(gl, packed.Width, packed.Height, packed.Specular);
        _metallicAtlas = new Texture2D(gl, packed.Width, packed.Height, packed.Metallic);
        _roughnessAtlas = new Texture2D(gl, packed.Width, packed.Height, packed.Roughness);
    }

    public void Bind(TextureUnit diffuseUnit = TextureUnit.Texture0,
                     TextureUnit normalUnit = TextureUnit.Texture1,
                     TextureUnit aoUnit = TextureUnit.Texture2,
                     TextureUnit specularUnit = TextureUnit.Texture3,
                     TextureUnit metallicUnit = TextureUnit.Texture4,
                     TextureUnit roughnessUnit = TextureUnit.Texture5)
    {
        _diffuseAtlas?.Bind(diffuseUnit);
        _normalAtlas?.Bind(normalUnit);
        _aoAtlas?.Bind(aoUnit);
        _specularAtlas?.Bind(specularUnit);
        _metallicAtlas?.Bind(metallicUnit);
        _roughnessAtlas?.Bind(roughnessUnit);
    }

    public bool TryGetUvs(ResourceLocation location, out (float U, float V, float Width, float Height) uv)
    {
        if (_packed is null)
        {
            uv = default;
            return false;
        }

        return _packed.TryGetUvs(location, out uv);
    }

    public void Dispose()
    {
        DisposeTextures();
    }

    private void DisposeTextures()
    {
        _diffuseAtlas?.Dispose();
        _normalAtlas?.Dispose();
        _aoAtlas?.Dispose();
        _specularAtlas?.Dispose();
        _metallicAtlas?.Dispose();
        _roughnessAtlas?.Dispose();
    }
}
