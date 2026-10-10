using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// One frame's passes and resources, declared through lambdas in execution order.
/// </summary>
public sealed class RenderGraph
{
    private readonly List<GraphTexture> _textures = [];
    private readonly List<GraphBuffer> _buffers = [];
    private readonly List<GraphPass> _passes = [];

    /// <summary>
    /// Brings a persistent texture into the graph. A null final state keeps the state of its last use.
    /// </summary>
    public TextureRef ImportTexture(string name, TextureHandle texture, TextureDesc desc, TextureAccess initial, TextureAccess? final)
    {
        _textures.Add(new GraphTexture(name, desc, new TextureImport(texture, initial, final)));
        return new TextureRef(_textures.Count - 1, TextureRef.AllMips, TextureRef.AllLayers);
    }

    /// <summary>
    /// Brings a persistent buffer into the graph. A null final state keeps the state of its last use.
    /// </summary>
    public BufferRef ImportBuffer(string name, BufferHandle buffer, BufferDesc desc, BufferAccess initial, BufferAccess? final)
    {
        _buffers.Add(new GraphBuffer(name, desc, new BufferImport(buffer, initial, final)));
        return new BufferRef(_buffers.Count - 1);
    }

    /// <summary>
    /// Adds a pass. The declare lambda runs immediately and the execute lambda runs inside the executor.
    /// </summary>
    public void AddPass(string name, Action<PassBuilder> declare, Action<PassContext> execute)
    {
        var builder = new PassBuilder(_textures, _buffers);
        declare(builder);
        _passes.Add(builder.Build(name, execute));
    }

    /// <summary>
    /// Returns an immutable description of every resource and pass in declaration order.
    /// </summary>
    public GraphDescription Describe() => new([.. _textures], [.. _buffers], [.. _passes]);
}
