namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A GPU device on one backend. Owns every resource, the descriptor heaps, the upload ring, and the frame lifecycle.
/// </summary>
public interface IGpuDevice : IDisposable
{
    /// <summary>
    /// The native API.
    /// </summary>
    GpuBackend Backend { get; }

    /// <summary>
    /// What the device reports about its adapter.
    /// </summary>
    GpuCapabilities Capabilities { get; }

    /// <summary>
    /// The validation message counts.
    /// </summary>
    GpuDiagnostics Diagnostics { get; }

    /// <summary>
    /// The timestamps of the frame that the latest <see cref="BeginFrame"/> waited for.
    /// </summary>
    GpuTimestamps CompletedTimestamps { get; }

    /// <summary>
    /// Creates a texture.
    /// </summary>
    /// <param name="desc">The texture description.</param>
    /// <param name="debugName">The name shown by GPU debuggers.</param>
    /// <returns>The texture.</returns>
    TextureHandle CreateTexture(TextureDesc desc, string debugName);

    /// <summary>
    /// Creates a buffer.
    /// </summary>
    /// <param name="desc">The buffer description.</param>
    /// <param name="debugName">The name shown by GPU debuggers.</param>
    /// <returns>The buffer.</returns>
    BufferHandle CreateBuffer(BufferDesc desc, string debugName);

    /// <summary>
    /// Creates a graphics pipeline.
    /// </summary>
    /// <param name="desc">The pipeline description.</param>
    /// <param name="debugName">The name shown by GPU debuggers.</param>
    /// <returns>The pipeline.</returns>
    PipelineHandle CreateGraphicsPipeline(GraphicsPipelineDesc desc, string debugName);

    /// <summary>
    /// Creates a compute pipeline.
    /// </summary>
    /// <param name="desc">The pipeline description.</param>
    /// <param name="debugName">The name shown by GPU debuggers.</param>
    /// <returns>The pipeline.</returns>
    PipelineHandle CreateComputePipeline(ComputePipelineDesc desc, string debugName);

    /// <summary>
    /// Creates a sampled view of a texture in the resource heap.
    /// </summary>
    /// <param name="texture">The texture.</param>
    /// <param name="view">The view description.</param>
    /// <returns>The view's heap index.</returns>
    BindlessIndex CreateShaderResourceView(TextureHandle texture, TextureViewDesc view);

    /// <summary>
    /// Creates a storage view of a texture in the resource heap.
    /// </summary>
    /// <param name="texture">The texture.</param>
    /// <param name="view">The view description.</param>
    /// <returns>The view's heap index.</returns>
    BindlessIndex CreateUnorderedAccessView(TextureHandle texture, TextureViewDesc view);

    /// <summary>
    /// Creates a read-only structured or raw view of a buffer in the resource heap.
    /// </summary>
    /// <param name="buffer">The buffer.</param>
    /// <param name="view">The view description.</param>
    /// <returns>The view's heap index.</returns>
    BindlessIndex CreateShaderResourceView(BufferHandle buffer, BufferViewDesc view);

    /// <summary>
    /// Creates a read-write structured or raw view of a buffer created with <see cref="BufferUsage.UnorderedAccess"/> in the resource heap.
    /// </summary>
    /// <param name="buffer">The buffer.</param>
    /// <param name="view">The view description.</param>
    /// <returns>The view's heap index.</returns>
    BindlessIndex CreateUnorderedAccessView(BufferHandle buffer, BufferViewDesc view);

    /// <summary>
    /// Releases a texture once the GPU has finished the current frame.
    /// </summary>
    /// <param name="texture">The texture.</param>
    void Release(TextureHandle texture);

    /// <summary>
    /// Releases a buffer once the GPU has finished the current frame.
    /// </summary>
    /// <param name="buffer">The buffer.</param>
    void Release(BufferHandle buffer);

    /// <summary>
    /// Frees a heap index once the GPU has finished the current frame.
    /// </summary>
    /// <param name="view">The view's heap index.</param>
    void Release(BindlessIndex view);

    /// <summary>
    /// Releases a pipeline once the GPU has finished the current frame. The handle is invalid at once.
    /// </summary>
    /// <param name="pipeline">The pipeline.</param>
    void Release(PipelineHandle pipeline);

    /// <summary>
    /// Returns the persistent mapping of an upload or readback buffer.
    /// </summary>
    /// <param name="buffer">A buffer created with <see cref="MemoryKind.Upload"/> or <see cref="MemoryKind.Readback"/>.</param>
    /// <returns>The buffer's mapped bytes.</returns>
    Span<byte> MapBuffer(BufferHandle buffer);

    /// <summary>
    /// Creates the swapchain for the surface passed in <see cref="GpuDeviceOptions"/>.
    /// </summary>
    /// <param name="desc">The swapchain description.</param>
    /// <returns>The swapchain.</returns>
    ISwapchain CreateSwapchain(SwapchainDesc desc);

    /// <summary>
    /// Waits for the frame slot to be free, retires released resources, and opens the frame's command list.
    /// </summary>
    /// <returns>The frame's command list.</returns>
    ICommandList BeginFrame();

    /// <summary>
    /// Submits the frame's command list and signals the frame fence.
    /// </summary>
    /// <param name="commands">The command list returned by <see cref="BeginFrame"/>.</param>
    void EndFrame(ICommandList commands);

    /// <summary>
    /// Allocates a slice of the current frame's upload ring.
    /// </summary>
    /// <param name="size">The size in bytes.</param>
    /// <param name="alignment">The required byte alignment of the slice offset.</param>
    /// <returns>The slice.</returns>
    UploadAllocation AllocateUpload(int size, int alignment);

    /// <summary>
    /// Returns the bytes an <see cref="AllocateUpload"/> at <paramref name="alignment"/> can still take from the current frame's upload ring slice.
    /// </summary>
    /// <param name="alignment">The required byte alignment of the slice offset.</param>
    long MeasureUploadSpace(int alignment);

    /// <summary>
    /// Blocks until the GPU has finished all submitted work.
    /// </summary>
    void WaitIdle();
}
