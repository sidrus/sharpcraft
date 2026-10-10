using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// The physical resources and views behind a graph's references for one execution.
/// </summary>
public sealed class GraphResourceTable(GraphDescription description)
{
    private readonly TextureHandle?[] _textures = new TextureHandle?[description.Textures.Count];
    private readonly BindlessIndex?[] _shaderResourceViews = new BindlessIndex?[description.Textures.Count];
    private readonly BufferHandle?[] _buffers = new BufferHandle?[description.Buffers.Count];

    /// <summary>
    /// Binds a graph texture to its physical texture and its whole-texture shader resource view.
    /// </summary>
    public void SetTexture(int index, TextureHandle texture, BindlessIndex? shaderResourceView)
    {
        _textures[index] = texture;
        _shaderResourceViews[index] = shaderResourceView;
    }

    /// <summary>
    /// Binds a graph buffer to its physical buffer.
    /// </summary>
    public void SetBuffer(int index, BufferHandle buffer)
    {
        _buffers[index] = buffer;
    }

    /// <summary>
    /// Returns the physical texture behind a reference.
    /// </summary>
    public TextureHandle Texture(TextureRef texture) =>
        _textures[texture.Index] ?? throw Unset("texture", description.Textures[texture.Index].Name);

    /// <summary>
    /// Returns the physical buffer behind a reference.
    /// </summary>
    public BufferHandle Buffer(BufferRef buffer) =>
        _buffers[buffer.Index] ?? throw Unset("buffer", description.Buffers[buffer.Index].Name);

    /// <summary>
    /// Returns the whole-texture shader resource view behind a reference.
    /// </summary>
    public BindlessIndex Bindless(TextureRef texture) =>
        _shaderResourceViews[texture.Index] ?? throw Unset("shader resource view", description.Textures[texture.Index].Name);

    private static InvalidOperationException Unset(string kind, string resource) =>
        new($"The {kind} of '{resource}' was never set.");
}
