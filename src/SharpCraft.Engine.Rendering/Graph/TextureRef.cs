namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A texture declared in a render graph, narrowed to one mip and one layer or covering every mip and every layer.
/// </summary>
/// <param name="Index">The texture's index in the graph.</param>
/// <param name="MipLevel">The mip level, or <see cref="AllMips"/> for every mip.</param>
/// <param name="Layer">The layer, or <see cref="AllLayers"/> for every layer.</param>
public readonly record struct TextureRef(int Index, int MipLevel, int Layer)
{
    /// <summary>
    /// The mip level that stands for every mip.
    /// </summary>
    public const int AllMips = -1;

    /// <summary>
    /// The layer that stands for every layer.
    /// </summary>
    public const int AllLayers = -1;

    /// <summary>
    /// Narrows the reference to one mip level.
    /// </summary>
    public TextureRef SelectMip(int level) => this with { MipLevel = level };

    /// <summary>
    /// Narrows the reference to one layer.
    /// </summary>
    public TextureRef SelectLayer(int layer) => this with { Layer = layer };
}
