using SharpGen.Runtime;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// The device's handle pools and every native object they own.
/// </summary>
/// <param name="renderTargetViews">The heap holding render target views.</param>
/// <param name="depthStencilViews">The heap holding depth stencil views.</param>
internal sealed class D3D12ResourceTable(D3D12DescriptorHeap renderTargetViews, D3D12DescriptorHeap depthStencilViews)
{
    private readonly HandlePool<D3D12Texture> _textures = new();
    private readonly HandlePool<D3D12Buffer> _buffers = new();
    private readonly HandlePool<D3D12Pipeline> _pipelines = new();
    private readonly HashSet<ComObject> _live = [];

    /// <summary>
    /// The heap holding render target views.
    /// </summary>
    public D3D12DescriptorHeap RenderTargetViews { get; } = renderTargetViews;

    /// <summary>
    /// The heap holding depth stencil views.
    /// </summary>
    public D3D12DescriptorHeap DepthStencilViews { get; } = depthStencilViews;

    /// <summary>
    /// Stores a texture and returns its handle.
    /// </summary>
    public TextureHandle Add(D3D12Texture texture)
    {
        _live.Add(texture.Resource);
        var slot = _textures.Add(texture);
        return new TextureHandle(slot.Index, slot.Generation);
    }

    /// <summary>
    /// Stores a buffer and returns its handle.
    /// </summary>
    public BufferHandle Add(D3D12Buffer buffer)
    {
        _live.Add(buffer.Resource);
        var slot = _buffers.Add(buffer);
        return new BufferHandle(slot.Index, slot.Generation);
    }

    /// <summary>
    /// Stores a pipeline and returns its handle.
    /// </summary>
    public PipelineHandle Add(D3D12Pipeline pipeline)
    {
        _live.Add(pipeline.State);
        var slot = _pipelines.Add(pipeline);
        return new PipelineHandle(slot.Index, slot.Generation);
    }

    /// <summary>
    /// Returns a live texture.
    /// </summary>
    public D3D12Texture Get(TextureHandle texture) => _textures.Get(new PoolSlot(texture.Index, texture.Generation));

    /// <summary>
    /// Returns a live buffer.
    /// </summary>
    public D3D12Buffer Get(BufferHandle buffer) => _buffers.Get(new PoolSlot(buffer.Index, buffer.Generation));

    /// <summary>
    /// Returns a live pipeline.
    /// </summary>
    public D3D12Pipeline Get(PipelineHandle pipeline) => _pipelines.Get(new PoolSlot(pipeline.Index, pipeline.Generation));

    /// <summary>
    /// Invalidates a texture handle and returns the texture, which stays alive until <see cref="Destroy"/>.
    /// </summary>
    public D3D12Texture Remove(TextureHandle texture) => _textures.Remove(new PoolSlot(texture.Index, texture.Generation));

    /// <summary>
    /// Invalidates a buffer handle and returns the buffer, which stays alive until <see cref="Destroy"/>.
    /// </summary>
    public D3D12Buffer Remove(BufferHandle buffer) => _buffers.Remove(new PoolSlot(buffer.Index, buffer.Generation));

    /// <summary>
    /// Invalidates a pipeline handle and returns the pipeline, which stays alive until <see cref="Destroy"/>.
    /// </summary>
    public D3D12Pipeline Remove(PipelineHandle pipeline) => _pipelines.Remove(new PoolSlot(pipeline.Index, pipeline.Generation));

    /// <summary>
    /// Releases a native object taken out of a pool.
    /// </summary>
    public void Destroy(ComObject native)
    {
        _live.Remove(native);
        native.Dispose();
    }

    /// <summary>
    /// Releases every native object still owned by the table.
    /// </summary>
    public void DestroyAll()
    {
        foreach (var native in _live)
        {
            native.Dispose();
        }

        _live.Clear();
    }
}
