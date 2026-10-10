using System.Numerics;
using SharpCraft.Engine.Rhi;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Declares the resources a pass creates and how it uses them.
/// </summary>
public sealed class PassBuilder
{
    private readonly List<GraphTexture> _graphTextures;
    private readonly List<GraphBuffer> _graphBuffers;
    private readonly List<GraphTextureUse> _textures = [];
    private readonly List<GraphBufferUse> _buffers = [];
    private readonly List<GraphColorAttachment> _colors = [];
    private GraphDepthAttachment? _depth;
    private bool _hasSideEffects;

    internal PassBuilder(List<GraphTexture> graphTextures, List<GraphBuffer> graphBuffers)
    {
        _graphTextures = graphTextures;
        _graphBuffers = graphBuffers;
    }

    /// <summary>
    /// Creates a transient texture that lives for this graph.
    /// </summary>
    public TextureRef CreateTexture(string name, TextureDesc desc)
    {
        _graphTextures.Add(new GraphTexture(name, desc, null));
        return new TextureRef(_graphTextures.Count - 1, TextureRef.AllMips, TextureRef.AllLayers);
    }

    /// <summary>
    /// Creates a transient buffer that lives for this graph.
    /// </summary>
    public BufferRef CreateBuffer(string name, BufferDesc desc)
    {
        _graphBuffers.Add(new GraphBuffer(name, desc, null));
        return new BufferRef(_graphBuffers.Count - 1);
    }

    /// <summary>
    /// Samples or loads the texture in shaders at the given stages.
    /// </summary>
    public void ReadTexture(TextureRef texture, BarrierSync stages = BarrierSync.PixelShading)
    {
        _textures.Add(new GraphTextureUse(texture, new TextureAccess(stages, BarrierAccess.ShaderResource, TextureLayout.ShaderResource)));
    }

    /// <summary>
    /// Renders into the texture as a color attachment. A reference covering every mip or every layer attaches mip 0 or layer 0.
    /// </summary>
    public void WriteColor(TextureRef texture, LoadOp load, Vector4 clearColor = default)
    {
        var target = ResolveAttachment(texture);
        _textures.Add(new GraphTextureUse(target, new TextureAccess(BarrierSync.RenderTarget, BarrierAccess.RenderTarget, TextureLayout.RenderTarget)));
        _colors.Add(new GraphColorAttachment(target.Index, target.MipLevel, target.Layer, load, clearColor));
    }

    /// <summary>
    /// Renders with mip 0 of one layer as a writable depth attachment, layer 0 for a reference covering every layer.
    /// </summary>
    public void WriteDepth(TextureRef texture, LoadOp load, float clearDepth = 0)
    {
        var target = ResolveDepthAttachment(texture);
        _textures.Add(new GraphTextureUse(target, new TextureAccess(BarrierSync.DepthStencil, BarrierAccess.DepthStencilWrite, TextureLayout.DepthStencilWrite)));
        _depth = new GraphDepthAttachment(target.Index, target.Layer, load, clearDepth, false);
    }

    /// <summary>
    /// Renders with mip 0 of one layer as a read-only depth attachment for depth testing, layer 0 for a reference covering every layer.
    /// </summary>
    public void ReadDepth(TextureRef texture)
    {
        var target = ResolveDepthAttachment(texture);
        _textures.Add(new GraphTextureUse(target, new TextureAccess(BarrierSync.DepthStencil, BarrierAccess.DepthStencilRead, TextureLayout.DepthStencilRead)));
        _depth = new GraphDepthAttachment(target.Index, target.Layer, LoadOp.Load, 0, true);
    }

    /// <summary>
    /// Reads and writes the texture as a storage texture in compute shaders.
    /// </summary>
    public void ReadWriteStorage(TextureRef texture)
    {
        _textures.Add(new GraphTextureUse(texture, new TextureAccess(BarrierSync.ComputeShading, BarrierAccess.UnorderedAccess, TextureLayout.UnorderedAccess)));
    }

    /// <summary>
    /// Reads the texture with copy commands.
    /// </summary>
    public void CopySource(TextureRef texture)
    {
        _textures.Add(new GraphTextureUse(texture, new TextureAccess(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource)));
    }

    /// <summary>
    /// Writes the texture with copy commands.
    /// </summary>
    public void CopyDest(TextureRef texture)
    {
        _textures.Add(new GraphTextureUse(texture, new TextureAccess(BarrierSync.Copy, BarrierAccess.CopyDest, TextureLayout.CopyDest)));
    }

    /// <summary>
    /// Reads the buffer in shaders at the given stages.
    /// </summary>
    public void ReadBuffer(BufferRef buffer, BarrierSync stages)
    {
        _buffers.Add(new GraphBufferUse(buffer, new BufferAccess(stages, BarrierAccess.ShaderResource)));
    }

    /// <summary>
    /// Binds the buffer as an index buffer.
    /// </summary>
    public void ReadIndexBuffer(BufferRef buffer)
    {
        _buffers.Add(new GraphBufferUse(buffer, new BufferAccess(BarrierSync.IndexInput, BarrierAccess.IndexBuffer)));
    }

    /// <summary>
    /// Writes the buffer as a storage buffer in compute shaders.
    /// </summary>
    public void WriteBuffer(BufferRef buffer)
    {
        _buffers.Add(new GraphBufferUse(buffer, new BufferAccess(BarrierSync.ComputeShading, BarrierAccess.UnorderedAccess)));
    }

    /// <summary>
    /// Reads the buffer with copy commands.
    /// </summary>
    public void CopySource(BufferRef buffer)
    {
        _buffers.Add(new GraphBufferUse(buffer, new BufferAccess(BarrierSync.Copy, BarrierAccess.CopySource)));
    }

    /// <summary>
    /// Writes the buffer with copy commands.
    /// </summary>
    public void CopyDest(BufferRef buffer)
    {
        _buffers.Add(new GraphBufferUse(buffer, new BufferAccess(BarrierSync.Copy, BarrierAccess.CopyDest)));
    }

    /// <summary>
    /// Marks the pass as never culled.
    /// </summary>
    public void MarkSideEffects()
    {
        _hasSideEffects = true;
    }

    internal GraphPass Build(string name, Action<PassContext> execute) =>
        new(name, [.. _textures], [.. _buffers], [.. _colors], _depth, _hasSideEffects, execute);

    private static TextureRef ResolveAttachment(TextureRef texture) =>
        new(
            texture.Index,
            texture.MipLevel == TextureRef.AllMips ? 0 : texture.MipLevel,
            texture.Layer == TextureRef.AllLayers ? 0 : texture.Layer);

    private static TextureRef ResolveDepthAttachment(TextureRef texture)
    {
        var target = ResolveAttachment(texture);
        ArgumentOutOfRangeException.ThrowIfNotEqual(target.MipLevel, 0, nameof(texture));
        return target;
    }
}
