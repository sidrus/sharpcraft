using System.Runtime.InteropServices;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Mathematics;
using NativeBufferBarrier = Vortice.Direct3D12.BufferBarrier;
using NativeGlobalBarrier = Vortice.Direct3D12.GlobalBarrier;
using NativeTextureBarrier = Vortice.Direct3D12.TextureBarrier;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// Records one frame's commands into a Direct3D 12 graphics command list with enhanced barriers.
/// </summary>
/// <param name="list">The native command list.</param>
/// <param name="resources">The device's resources, which handles resolve against.</param>
internal sealed class D3D12CommandList(ID3D12GraphicsCommandList7 list, D3D12ResourceTable resources) : ICommandList
{
    private const int TickSize = sizeof(ulong);

    private D3D12FrameTimestamps? _timestamps;
    private bool _computeBound;

    /// <summary>
    /// The native command list.
    /// </summary>
    public ID3D12GraphicsCommandList7 Native { get; } = list;

    /// <inheritdoc />
    public ulong FrameNumber => Timestamps.FrameNumber;

    private D3D12FrameTimestamps Timestamps =>
        _timestamps ?? throw new InvalidOperationException("The command list has not been opened for a frame.");

    /// <summary>
    /// Reopens the list on a frame's allocator with no pipeline bound, writing timestamps into the frame slot's queries.
    /// </summary>
    public void Reset(ID3D12CommandAllocator allocator, D3D12FrameTimestamps timestamps)
    {
        Native.Reset(allocator);
        _timestamps = timestamps;
        _computeBound = false;
    }

    /// <summary>
    /// Resolves every written timestamp into the frame slot's readback buffer at its slot's offset.
    /// </summary>
    public void ResolveTimestamps()
    {
        var timestamps = Timestamps;
        var readback = resources.Get(timestamps.Readback).Resource;
        foreach (var run in timestamps.Writes.FindRuns())
        {
            Native.ResolveQueryData(timestamps.Heap, QueryType.Timestamp, (uint)run.First, (uint)run.Count, readback, (ulong)(run.First * TickSize));
        }
    }

    /// <inheritdoc />
    public void Barrier(ReadOnlySpan<GlobalBarrier> global, ReadOnlySpan<BufferBarrier> buffers, ReadOnlySpan<TextureBarrier> textures)
    {
        var groups = new List<BarrierGroup>(3);
        if (!global.IsEmpty)
        {
            groups.Add(new BarrierGroup(ToNative(global)));
        }

        if (!buffers.IsEmpty)
        {
            groups.Add(new BarrierGroup(ToNative(buffers)));
        }

        if (!textures.IsEmpty)
        {
            groups.Add(new BarrierGroup(ToNative(textures)));
        }

        if (groups.Count > 0)
        {
            Native.ResourceBarrier(groups.ToArray());
        }
    }

    /// <inheritdoc />
    public void BeginRendering(RenderingDesc rendering)
    {
        var views = new CpuDescriptorHandle[rendering.Colors.Count];
        for (var i = 0; i < views.Length; i++)
        {
            var attachment = rendering.Colors[i];
            views[i] = GetRenderTargetView(attachment.Texture);
            if (attachment.Load == LoadOp.Clear)
            {
                Native.ClearRenderTargetView(views[i], new Color4(attachment.ClearColor));
            }
        }

        CpuDescriptorHandle? depthView = null;
        if (rendering.Depth is { } depth)
        {
            var view = GetDepthStencilView(depth, nameof(rendering));
            if (depth.Load == LoadOp.Clear)
            {
                Native.ClearDepthStencilView(view, ClearFlags.Depth, depth.ClearDepth, 0);
            }

            depthView = view;
        }

        Native.OMSetRenderTargets(views, depthView);
        var area = rendering.Area;
        SetViewport(new Viewport(area.X, area.Y, area.Width, area.Height, 0f, 1f));
        SetScissor(area);
    }

    /// <inheritdoc />
    public void EndRendering()
    {
    }

    /// <inheritdoc />
    public void SetViewport(Viewport viewport) =>
        Native.RSSetViewport(viewport.X, viewport.Y, viewport.Width, viewport.Height, viewport.MinDepth, viewport.MaxDepth);

    /// <inheritdoc />
    public void SetScissor(Rectangle scissor) =>
        Native.RSSetScissorRect(new RawRect(scissor.X, scissor.Y, scissor.X + scissor.Width, scissor.Y + scissor.Height));

    /// <inheritdoc />
    public void SetPipeline(PipelineHandle pipeline)
    {
        var bound = resources.Get(pipeline);
        Native.SetPipelineState(bound.State);
        _computeBound = bound.IsCompute;
        if (!bound.IsCompute)
        {
            Native.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        }
    }

    /// <inheritdoc />
    public unsafe void PushConstants<T>(in T constants) where T : unmanaged
    {
        var dwords = (sizeof(T) + sizeof(uint) - 1) / sizeof(uint);
        if (dwords > D3D12RootSignature.PassConstantDwords)
        {
            throw new ArgumentException($"Pass constants of {sizeof(T)} bytes exceed {D3D12RootSignature.PassConstantDwords * sizeof(uint)} bytes.", nameof(constants));
        }

        Span<uint> padded = stackalloc uint[D3D12RootSignature.PassConstantDwords];
        MemoryMarshal.Write(MemoryMarshal.AsBytes(padded), in constants);
        fixed (uint* data = padded)
        {
            if (_computeBound)
            {
                Native.SetComputeRoot32BitConstants(D3D12RootSignature.PassConstantsParameter, (uint)dwords, data, 0);
            }
            else
            {
                Native.SetGraphicsRoot32BitConstants(D3D12RootSignature.PassConstantsParameter, (uint)dwords, data, 0);
            }
        }
    }

    /// <inheritdoc />
    public void SetConstantBuffer(UploadAllocation constants)
    {
        var address = resources.Get(constants.Buffer).Resource.GPUVirtualAddress + (ulong)constants.Offset;
        if (_computeBound)
        {
            Native.SetComputeRootConstantBufferView(D3D12RootSignature.ConstantBufferParameter, address);
        }
        else
        {
            Native.SetGraphicsRootConstantBufferView(D3D12RootSignature.ConstantBufferParameter, address);
        }
    }

    /// <inheritdoc />
    public void SetIndexBuffer(BufferHandle buffer, IndexFormat format, long offset)
    {
        var bound = resources.Get(buffer);
        var view = new IndexBufferView(bound.Resource.GPUVirtualAddress + (ulong)offset, (uint)(bound.Desc.Size - offset), D3D12Formats.ToDxgi(format));
        Native.IASetIndexBuffer(view);
    }

    /// <inheritdoc />
    public void Draw(int vertexCount, int instanceCount, int firstVertex, int firstInstance) =>
        Native.DrawInstanced((uint)vertexCount, (uint)instanceCount, (uint)firstVertex, (uint)firstInstance);

    /// <inheritdoc />
    public void DrawIndexed(int indexCount, int instanceCount, int firstIndex, int vertexOffset, int firstInstance) =>
        Native.DrawIndexedInstanced((uint)indexCount, (uint)instanceCount, (uint)firstIndex, vertexOffset, (uint)firstInstance);

    /// <inheritdoc />
    public void Dispatch(int groupsX, int groupsY, int groupsZ) =>
        Native.Dispatch((uint)groupsX, (uint)groupsY, (uint)groupsZ);

    /// <inheritdoc />
    public void CopyBuffer(BufferHandle source, long sourceOffset, BufferHandle destination, long destinationOffset, long size) =>
        Native.CopyBufferRegion(resources.Get(destination).Resource, (ulong)destinationOffset, resources.Get(source).Resource, (ulong)sourceOffset, (ulong)size);

    /// <inheritdoc />
    public void CopyBufferToTexture(UploadAllocation source, TextureHandle destination, TextureRegion region)
    {
        var texture = resources.Get(destination);
        var footprint = CreateFootprint(texture.Desc.Format, region) with { Offset = (ulong)source.Offset };
        var from = new TextureCopyLocation(resources.Get(source.Buffer).Resource, footprint);
        var to = new TextureCopyLocation(texture.Resource, GetSubresource(texture.Desc, region));
        Native.CopyTextureRegion(to, (uint)region.X, (uint)region.Y, 0, from, null);
    }

    /// <inheritdoc />
    public void CopyTextureToBuffer(TextureHandle source, TextureRegion region, BufferHandle destination)
    {
        var texture = resources.Get(source);
        var from = new TextureCopyLocation(texture.Resource, GetSubresource(texture.Desc, region));
        var to = new TextureCopyLocation(resources.Get(destination).Resource, CreateFootprint(texture.Desc.Format, region));
        var box = new Box(region.X, region.Y, 0, region.X + region.Width, region.Y + region.Height, 1);
        Native.CopyTextureRegion(to, 0, 0, 0, from, box);
    }

    /// <inheritdoc />
    public void BeginEvent(string name) => Native.BeginEvent(name);

    /// <inheritdoc />
    public void EndEvent() => Native.EndEvent();

    /// <inheritdoc />
    public void WriteTimestamp(int index)
    {
        var timestamps = Timestamps;
        timestamps.Writes.Add(index);
        Native.EndQuery(timestamps.Heap, QueryType.Timestamp, (uint)index);
    }

    private static PlacedSubresourceFootPrint CreateFootprint(Format format, TextureRegion region) => new()
    {
        Footprint = new SubresourceFootPrint(
            D3D12Formats.ToDxgi(format),
            (uint)region.Width,
            (uint)region.Height,
            1,
            (uint)TextureCopy.RowPitch(format, region.Width))
    };

    private CpuDescriptorHandle GetRenderTargetView(TextureHandle texture)
    {
        var view = resources.Get(texture).RenderTargetView
            ?? throw new InvalidOperationException($"Texture {texture.Index} was not created with TextureUsage.RenderTarget.");
        return resources.RenderTargetViews.GetCpuHandle(view);
    }

    private CpuDescriptorHandle GetDepthStencilView(DepthAttachment depth, string parameterName)
    {
        var texture = resources.Get(depth.Texture);
        if (texture.DepthStencilViews.Count == 0)
        {
            throw new InvalidOperationException($"Texture {depth.Texture.Index} was not created with TextureUsage.DepthStencil.");
        }

        if (depth.Layer < 0 || depth.Layer >= texture.DepthStencilViews.Count)
        {
            throw new ArgumentOutOfRangeException(parameterName, depth.Layer, $"Texture {depth.Texture.Index} has {texture.DepthStencilViews.Count} layers.");
        }

        var views = texture.DepthStencilViews[depth.Layer];
        return resources.DepthStencilViews.GetCpuHandle(depth.ReadOnly ? views.ReadOnly : views.Writable);
    }

    private static uint GetSubresource(TextureDesc desc, TextureRegion region) =>
        (uint)(region.MipLevel + region.Layer * desc.MipLevels);

    private static NativeGlobalBarrier[] ToNative(ReadOnlySpan<GlobalBarrier> barriers)
    {
        var native = new NativeGlobalBarrier[barriers.Length];
        for (var i = 0; i < barriers.Length; i++)
        {
            var barrier = barriers[i];
            native[i] = new NativeGlobalBarrier(
                D3D12Barriers.ToNative(barrier.SyncBefore),
                D3D12Barriers.ToNative(barrier.SyncAfter),
                D3D12Barriers.ToNative(barrier.AccessBefore),
                D3D12Barriers.ToNative(barrier.AccessAfter));
        }

        return native;
    }

    private NativeBufferBarrier[] ToNative(ReadOnlySpan<BufferBarrier> barriers)
    {
        var native = new NativeBufferBarrier[barriers.Length];
        for (var i = 0; i < barriers.Length; i++)
        {
            var barrier = barriers[i];
            native[i] = new NativeBufferBarrier
            {
                SyncBefore = D3D12Barriers.ToNative(barrier.SyncBefore),
                SyncAfter = D3D12Barriers.ToNative(barrier.SyncAfter),
                AccessBefore = D3D12Barriers.ToNative(barrier.AccessBefore),
                AccessAfter = D3D12Barriers.ToNative(barrier.AccessAfter),
                Resource = resources.Get(barrier.Buffer).Resource,
                Offset = 0,
                Size = ulong.MaxValue
            };
        }

        return native;
    }

    private NativeTextureBarrier[] ToNative(ReadOnlySpan<TextureBarrier> barriers)
    {
        var native = new NativeTextureBarrier[barriers.Length];
        for (var i = 0; i < barriers.Length; i++)
        {
            var barrier = barriers[i];
            native[i] = new NativeTextureBarrier
            {
                SyncBefore = D3D12Barriers.ToNative(barrier.SyncBefore),
                SyncAfter = D3D12Barriers.ToNative(barrier.SyncAfter),
                AccessBefore = D3D12Barriers.ToNative(barrier.AccessBefore),
                AccessAfter = D3D12Barriers.ToNative(barrier.AccessAfter),
                LayoutBefore = D3D12Barriers.ToNative(barrier.LayoutBefore),
                LayoutAfter = D3D12Barriers.ToNative(barrier.LayoutAfter),
                Resource = resources.Get(barrier.Texture).Resource,
                Subresources = new BarrierSubresourceRange
                {
                    IndexOrFirstMipLevel = (uint)barrier.Range.FirstMip,
                    NumMipLevels = (uint)barrier.Range.MipCount,
                    FirstArraySlice = (uint)barrier.Range.FirstLayer,
                    NumArraySlices = (uint)barrier.Range.LayerCount,
                    FirstPlane = 0,
                    NumPlanes = 1
                },
                Flags = barrier.Discard ? TextureBarrierFlags.Discard : TextureBarrierFlags.None
            };
        }

        return native;
    }
}
