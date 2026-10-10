namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Records GPU commands for one frame.
/// </summary>
public interface ICommandList
{
    /// <summary>
    /// The fence value this frame's <see cref="IGpuDevice.EndFrame"/> signals, strictly increasing across frames.
    /// </summary>
    ulong FrameNumber { get; }

    /// <summary>
    /// Records one batch of barriers.
    /// </summary>
    /// <param name="global">Barriers over every resource.</param>
    /// <param name="buffers">Barriers over single buffers.</param>
    /// <param name="textures">Barriers and layout transitions over texture mips.</param>
    void Barrier(ReadOnlySpan<GlobalBarrier> global, ReadOnlySpan<BufferBarrier> buffers, ReadOnlySpan<TextureBarrier> textures);

    /// <summary>
    /// Begins a dynamic rendering scope and sets the viewport and scissor to the render area.
    /// </summary>
    /// <param name="rendering">The attachments and render area.</param>
    void BeginRendering(RenderingDesc rendering);

    /// <summary>
    /// Ends the current rendering scope.
    /// </summary>
    void EndRendering();

    /// <summary>
    /// Sets the viewport transform.
    /// </summary>
    /// <param name="viewport">The viewport with a top-left origin.</param>
    void SetViewport(Viewport viewport);

    /// <summary>
    /// Sets the scissor rectangle.
    /// </summary>
    /// <param name="scissor">The pixels that may be written.</param>
    void SetScissor(Rectangle scissor);

    /// <summary>
    /// Binds a graphics or compute pipeline.
    /// </summary>
    /// <param name="pipeline">The pipeline.</param>
    void SetPipeline(PipelineHandle pipeline);

    /// <summary>
    /// Sets the pass constants, at most 64 bytes.
    /// </summary>
    /// <typeparam name="T">The constants struct, mirroring the shader's pass constants.</typeparam>
    /// <param name="constants">The constants.</param>
    void PushConstants<T>(in T constants) where T : unmanaged;

    /// <summary>
    /// Binds an upload ring slice as the constant buffer.
    /// </summary>
    /// <param name="constants">The slice holding the constants.</param>
    void SetConstantBuffer(UploadAllocation constants);

    /// <summary>
    /// Binds an index buffer.
    /// </summary>
    /// <param name="buffer">The index buffer.</param>
    /// <param name="format">The index width.</param>
    /// <param name="offset">The byte offset of the first index.</param>
    void SetIndexBuffer(BufferHandle buffer, IndexFormat format, long offset);

    /// <summary>
    /// Draws non-indexed triangles.
    /// </summary>
    /// <param name="vertexCount">The vertices per instance.</param>
    /// <param name="instanceCount">The number of instances.</param>
    /// <param name="firstVertex">The first vertex.</param>
    /// <param name="firstInstance">The first instance.</param>
    void Draw(int vertexCount, int instanceCount, int firstVertex, int firstInstance);

    /// <summary>
    /// Draws indexed triangles.
    /// </summary>
    /// <param name="indexCount">The indices per instance.</param>
    /// <param name="instanceCount">The number of instances.</param>
    /// <param name="firstIndex">The first index.</param>
    /// <param name="vertexOffset">The value added to each index.</param>
    /// <param name="firstInstance">The first instance.</param>
    void DrawIndexed(int indexCount, int instanceCount, int firstIndex, int vertexOffset, int firstInstance);

    /// <summary>
    /// Dispatches compute thread groups.
    /// </summary>
    /// <param name="groupsX">The groups along X.</param>
    /// <param name="groupsY">The groups along Y.</param>
    /// <param name="groupsZ">The groups along Z.</param>
    void Dispatch(int groupsX, int groupsY, int groupsZ);

    /// <summary>
    /// Copies bytes between buffers.
    /// </summary>
    /// <param name="source">The source buffer.</param>
    /// <param name="sourceOffset">The first source byte.</param>
    /// <param name="destination">The destination buffer.</param>
    /// <param name="destinationOffset">The first destination byte.</param>
    /// <param name="size">The number of bytes.</param>
    void CopyBuffer(BufferHandle source, long sourceOffset, BufferHandle destination, long destinationOffset, long size);

    /// <summary>
    /// Copies rows laid out at <see cref="TextureCopy.RowPitch"/> from an upload slice into a texture region.
    /// </summary>
    /// <param name="source">The upload slice.</param>
    /// <param name="destination">The texture.</param>
    /// <param name="region">The texels written.</param>
    void CopyBufferToTexture(UploadAllocation source, TextureHandle destination, TextureRegion region);

    /// <summary>
    /// Copies a texture region into a buffer, one row every <see cref="TextureCopy.RowPitch"/> bytes from offset 0.
    /// </summary>
    /// <param name="source">The texture.</param>
    /// <param name="region">The texels read.</param>
    /// <param name="destination">The buffer.</param>
    void CopyTextureToBuffer(TextureHandle source, TextureRegion region, BufferHandle destination);

    /// <summary>
    /// Opens a named debug event.
    /// </summary>
    /// <param name="name">The event name shown by GPU debuggers.</param>
    void BeginEvent(string name);

    /// <summary>
    /// Closes the innermost debug event.
    /// </summary>
    void EndEvent();

    /// <summary>
    /// Writes the GPU timestamp at the bottom of the pipe into one of the frame's timestamp slots.
    /// </summary>
    /// <param name="index">The slot, in [0, <see cref="TimestampQueries.Capacity"/>).</param>
    /// <exception cref="ArgumentOutOfRangeException">The slot is outside the capacity.</exception>
    void WriteTimestamp(int index);
}
