namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// Block textures packed on the CPU into six RGBA8 layers that share one tile layout.
/// </summary>
public sealed class PackedAtlas : IAtlasUvs
{
    /// <summary>
    /// The atlas width in texels.
    /// </summary>
    public required int Width { get; init; }

    /// <summary>
    /// The atlas height in texels.
    /// </summary>
    public required int Height { get; init; }

    /// <summary>
    /// The base color layer, sRGB encoded.
    /// </summary>
    public required byte[] Diffuse { get; init; }

    /// <summary>
    /// The tangent-space normal layer.
    /// </summary>
    public required byte[] Normal { get; init; }

    /// <summary>
    /// The ambient occlusion layer.
    /// </summary>
    public required byte[] Ao { get; init; }

    /// <summary>
    /// The specular layer.
    /// </summary>
    public required byte[] Specular { get; init; }

    /// <summary>
    /// The metallic layer.
    /// </summary>
    public required byte[] Metallic { get; init; }

    /// <summary>
    /// The roughness layer.
    /// </summary>
    public required byte[] Roughness { get; init; }

    /// <summary>
    /// The UV rectangle of each packed texture.
    /// </summary>
    public required IReadOnlyDictionary<ResourceLocation, (float U, float V, float Width, float Height)> Uvs { get; init; }

    /// <inheritdoc />
    public bool TryGetUvs(ResourceLocation location, out (float U, float V, float Width, float Height) uv) =>
        Uvs.TryGetValue(location, out uv);
}
