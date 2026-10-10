using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Graph;

/// <summary>
/// A command list that records only its rendering scopes, because NSubstitute cannot proxy the span parameters of <see cref="ICommandList.Barrier"/>.
/// </summary>
internal sealed class RecordingCommandList : ICommandList
{
    private readonly List<RenderingDesc> _renderings = [];

    public IReadOnlyList<RenderingDesc> Renderings => _renderings;

    public ulong FrameNumber => 0;

    public void Barrier(ReadOnlySpan<GlobalBarrier> global, ReadOnlySpan<BufferBarrier> buffers, ReadOnlySpan<TextureBarrier> textures)
    {
    }

    public void BeginRendering(RenderingDesc rendering)
    {
        _renderings.Add(rendering);
    }

    public void EndRendering()
    {
    }

    public void SetViewport(Viewport viewport)
    {
    }

    public void SetScissor(Rectangle scissor)
    {
    }

    public void SetPipeline(PipelineHandle pipeline)
    {
    }

    public void PushConstants<T>(in T constants)
        where T : unmanaged
    {
    }

    public void SetConstantBuffer(UploadAllocation constants)
    {
    }

    public void SetIndexBuffer(BufferHandle buffer, IndexFormat format, long offset)
    {
    }

    public void Draw(int vertexCount, int instanceCount, int firstVertex, int firstInstance)
    {
    }

    public void DrawIndexed(int indexCount, int instanceCount, int firstIndex, int vertexOffset, int firstInstance)
    {
    }

    public void Dispatch(int groupsX, int groupsY, int groupsZ)
    {
    }

    public void CopyBuffer(BufferHandle source, long sourceOffset, BufferHandle destination, long destinationOffset, long size)
    {
    }

    public void CopyBufferToTexture(UploadAllocation source, TextureHandle destination, TextureRegion region)
    {
    }

    public void CopyTextureToBuffer(TextureHandle source, TextureRegion region, BufferHandle destination)
    {
    }

    public void BeginEvent(string name)
    {
    }

    public void EndEvent()
    {
    }

    public void WriteTimestamp(int index)
    {
    }
}
