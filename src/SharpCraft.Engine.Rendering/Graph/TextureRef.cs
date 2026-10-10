namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A texture declared in a render graph, narrowed to one mip or covering every mip.
/// </summary>
/// <param name="Index">The texture's index in the graph.</param>
/// <param name="MipLevel">The mip level, or <see cref="AllMips"/> for the whole texture.</param>
public readonly record struct TextureRef(int Index, int MipLevel)
{
    /// <summary>
    /// The mip level that stands for the whole texture.
    /// </summary>
    public const int AllMips = -1;

    /// <summary>
    /// Narrows the reference to one mip level.
    /// </summary>
    public TextureRef SelectMip(int level) => this with { MipLevel = level };
}
