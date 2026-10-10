using System.Runtime.InteropServices;
using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// Records one frame's commands into a Vulkan command buffer.
/// </summary>
/// <param name="device">The device that owns the resources the commands reference.</param>
/// <param name="handle">The command buffer.</param>
/// <param name="timestamps">The frame slot's timestamp queries.</param>
internal sealed unsafe class VulkanCommandList(VulkanDevice device, VkCommandBuffer handle, VulkanFrameTimestamps timestamps) : ICommandList
{
    private readonly VkDeviceApi _api = device.Api;

    /// <summary>
    /// The command buffer.
    /// </summary>
    public VkCommandBuffer Handle { get; } = handle;

    /// <summary>
    /// The frame slot's timestamp queries.
    /// </summary>
    public VulkanFrameTimestamps Timestamps { get; } = timestamps;

    /// <inheritdoc />
    public ulong FrameNumber => Timestamps.FrameNumber;

    /// <summary>
    /// Records the reset of every timestamp query, which must precede the frame's first write.
    /// </summary>
    public void ResetTimestamps()
    {
        _api.vkCmdResetQueryPool(Handle, Timestamps.Pool, 0, TimestampQueries.Capacity);
    }

    /// <inheritdoc />
    public void WriteTimestamp(int index)
    {
        Timestamps.Writes.Add(index);
        _api.vkCmdWriteTimestamp2(Handle, VkPipelineStageFlags2.BottomOfPipe, Timestamps.Pool, (uint)index);
    }

    /// <inheritdoc />
    public void Barrier(ReadOnlySpan<GlobalBarrier> global, ReadOnlySpan<BufferBarrier> buffers, ReadOnlySpan<TextureBarrier> textures)
    {
        if (global.IsEmpty && buffers.IsEmpty && textures.IsEmpty)
        {
            return;
        }

        var memoryBarriers = new VkMemoryBarrier2[global.Length];
        for (var index = 0; index < global.Length; index++)
        {
            memoryBarriers[index] = VulkanBarriers.ToVk(global[index]);
        }

        var bufferBarriers = new VkBufferMemoryBarrier2[buffers.Length];
        for (var index = 0; index < buffers.Length; index++)
        {
            bufferBarriers[index] = VulkanBarriers.ToVk(buffers[index], device.Resolve(buffers[index].Buffer).Buffer);
        }

        var imageBarriers = new VkImageMemoryBarrier2[textures.Length];
        for (var index = 0; index < textures.Length; index++)
        {
            imageBarriers[index] = VulkanBarriers.ToVk(textures[index], device.Resolve(textures[index].Texture));
        }

        fixed (VkMemoryBarrier2* memoryPointer = memoryBarriers)
        fixed (VkBufferMemoryBarrier2* bufferPointer = bufferBarriers)
        fixed (VkImageMemoryBarrier2* imagePointer = imageBarriers)
        {
            var dependency = new VkDependencyInfo
            {
                memoryBarrierCount = (uint)memoryBarriers.Length,
                pMemoryBarriers = memoryPointer,
                bufferMemoryBarrierCount = (uint)bufferBarriers.Length,
                pBufferMemoryBarriers = bufferPointer,
                imageMemoryBarrierCount = (uint)imageBarriers.Length,
                pImageMemoryBarriers = imagePointer
            };
            _api.vkCmdPipelineBarrier2(Handle, &dependency);
        }
    }

    /// <inheritdoc />
    public void BeginRendering(RenderingDesc rendering)
    {
        var attachments = new VkRenderingAttachmentInfo[rendering.Colors.Count];
        for (var index = 0; index < attachments.Length; index++)
        {
            var color = rendering.Colors[index];
            attachments[index] = new VkRenderingAttachmentInfo
            {
                imageView = GetAttachmentView(color.Texture, 0, nameof(rendering)),
                imageLayout = VkImageLayout.ColorAttachmentOptimal,
                loadOp = VulkanFormats.ToVk(color.Load),
                storeOp = VulkanFormats.ToVk(color.Store),
                clearValue = new VkClearValue(color.ClearColor.X, color.ClearColor.Y, color.ClearColor.Z, color.ClearColor.W)
            };
        }

        var depthAttachment = new VkRenderingAttachmentInfo();
        if (rendering.Depth is { } depth)
        {
            depthAttachment = new VkRenderingAttachmentInfo
            {
                imageView = GetAttachmentView(depth.Texture, depth.Layer, nameof(rendering)),
                imageLayout = depth.ReadOnly ? VkImageLayout.DepthReadOnlyOptimal : VkImageLayout.DepthAttachmentOptimal,
                loadOp = VulkanFormats.ToVk(depth.Load),
                storeOp = depth.ReadOnly ? VkAttachmentStoreOp.None : VulkanFormats.ToVk(depth.Store),
                clearValue = new VkClearValue { depthStencil = new VkClearDepthStencilValue(depth.ClearDepth, 0) }
            };
        }

        fixed (VkRenderingAttachmentInfo* attachmentsPointer = attachments)
        {
            var renderingInfo = new VkRenderingInfo
            {
                renderArea = ToVk(rendering.Area),
                layerCount = 1,
                colorAttachmentCount = (uint)attachments.Length,
                pColorAttachments = attachmentsPointer,
                pDepthAttachment = rendering.Depth is null ? null : &depthAttachment
            };
            _api.vkCmdBeginRendering(Handle, &renderingInfo);
        }

        var area = rendering.Area;
        SetViewport(new Viewport(area.X, area.Y, area.Width, area.Height, 0f, 1f));
        SetScissor(area);
    }

    /// <inheritdoc />
    public void EndRendering()
    {
        _api.vkCmdEndRendering(Handle);
    }

    /// <inheritdoc />
    public void SetViewport(Viewport viewport)
    {
        var flipped = new VkViewport
        {
            x = viewport.X,
            y = viewport.Y + viewport.Height,
            width = viewport.Width,
            height = -viewport.Height,
            minDepth = viewport.MinDepth,
            maxDepth = viewport.MaxDepth
        };
        _api.vkCmdSetViewport(Handle, 0, 1, &flipped);
    }

    /// <inheritdoc />
    public void SetScissor(Rectangle scissor)
    {
        var rect = ToVk(scissor);
        _api.vkCmdSetScissor(Handle, 0, 1, &rect);
    }

    /// <inheritdoc />
    public void SetPipeline(PipelineHandle pipeline)
    {
        var resolved = device.Resolve(pipeline);
        _api.vkCmdBindPipeline(Handle, resolved.BindPoint, resolved.Pipeline);
    }

    /// <inheritdoc />
    public void PushConstants<T>(in T constants) where T : unmanaged
    {
        var size = sizeof(T);
        if (size > VulkanBindingModel.PushConstantSize)
        {
            throw new ArgumentException($"Pass constants of {size} bytes exceed the {VulkanBindingModel.PushConstantSize}-byte limit.", nameof(constants));
        }

        var paddedSize = (size + sizeof(uint) - 1) / sizeof(uint) * sizeof(uint);
        Span<byte> padded = stackalloc byte[VulkanBindingModel.PushConstantSize];
        MemoryMarshal.Write(padded, in constants);
        fixed (byte* data = padded)
        {
            _api.vkCmdPushConstants(Handle, device.BindingModel.PipelineLayout, VkShaderStageFlags.All, 0, (uint)paddedSize, data);
        }
    }

    /// <inheritdoc />
    public void SetConstantBuffer(UploadAllocation constants)
    {
        device.BindingModel.BindConstantBuffer(Handle, (uint)constants.Offset);
    }

    /// <inheritdoc />
    public void SetIndexBuffer(BufferHandle buffer, IndexFormat format, long offset)
    {
        _api.vkCmdBindIndexBuffer(Handle, device.Resolve(buffer).Buffer, (ulong)offset, VulkanFormats.ToVk(format));
    }

    /// <inheritdoc />
    public void Draw(int vertexCount, int instanceCount, int firstVertex, int firstInstance)
    {
        _api.vkCmdDraw(Handle, (uint)vertexCount, (uint)instanceCount, (uint)firstVertex, (uint)firstInstance);
    }

    /// <inheritdoc />
    public void DrawIndexed(int indexCount, int instanceCount, int firstIndex, int vertexOffset, int firstInstance)
    {
        _api.vkCmdDrawIndexed(Handle, (uint)indexCount, (uint)instanceCount, (uint)firstIndex, vertexOffset, (uint)firstInstance);
    }

    /// <inheritdoc />
    public void Dispatch(int groupsX, int groupsY, int groupsZ)
    {
        _api.vkCmdDispatch(Handle, (uint)groupsX, (uint)groupsY, (uint)groupsZ);
    }

    /// <inheritdoc />
    public void CopyBuffer(BufferHandle source, long sourceOffset, BufferHandle destination, long destinationOffset, long size)
    {
        var region = new VkBufferCopy
        {
            srcOffset = (ulong)sourceOffset,
            dstOffset = (ulong)destinationOffset,
            size = (ulong)size
        };
        _api.vkCmdCopyBuffer(Handle, device.Resolve(source).Buffer, device.Resolve(destination).Buffer, 1, &region);
    }

    /// <inheritdoc />
    public void CopyBufferToTexture(UploadAllocation source, TextureHandle destination, TextureRegion region)
    {
        var texture = device.Resolve(destination);
        var copy = DescribeCopy(texture.Desc.Format, region);
        copy.bufferOffset = (ulong)source.Offset;
        _api.vkCmdCopyBufferToImage(Handle, device.Resolve(source.Buffer).Buffer, texture.Image, VkImageLayout.TransferDstOptimal, 1, &copy);
    }

    /// <inheritdoc />
    public void CopyTextureToBuffer(TextureHandle source, TextureRegion region, BufferHandle destination)
    {
        var texture = device.Resolve(source);
        var copy = DescribeCopy(texture.Desc.Format, region);
        _api.vkCmdCopyImageToBuffer(Handle, texture.Image, VkImageLayout.TransferSrcOptimal, device.Resolve(destination).Buffer, 1, &copy);
    }

    /// <inheritdoc />
    public void BeginEvent(string name)
    {
        if (!device.DebugUtilsEnabled)
        {
            return;
        }

        fixed (byte* namePointer = NullTerminatedUtf8.Encode(name))
        {
            var label = new VkDebugUtilsLabelEXT { pLabelName = namePointer };
            device.InstanceApi.vkCmdBeginDebugUtilsLabelEXT(Handle, &label);
        }
    }

    /// <inheritdoc />
    public void EndEvent()
    {
        if (device.DebugUtilsEnabled)
        {
            device.InstanceApi.vkCmdEndDebugUtilsLabelEXT(Handle);
        }
    }

    private static VkBufferImageCopy DescribeCopy(Format format, TextureRegion region) => new()
    {
        bufferRowLength = (uint)(TextureCopy.RowPitch(format, region.Width) / TextureCopy.BytesPerPixel(format)),
        bufferImageHeight = 0,
        imageSubresource = new VkImageSubresourceLayers(VulkanFormats.ToAspect(format), (uint)region.MipLevel, (uint)region.Layer, 1),
        imageOffset = new VkOffset3D(region.X, region.Y, 0),
        imageExtent = new VkExtent3D((uint)region.Width, (uint)region.Height, 1)
    };

    private VkImageView GetAttachmentView(TextureHandle texture, int layer, string parameterName)
    {
        var views = device.Resolve(texture).AttachmentViews;
        if (views.Count == 0)
        {
            throw new InvalidOperationException($"Texture {texture.Index} was not created with TextureUsage.RenderTarget or TextureUsage.DepthStencil.");
        }

        if (layer < 0 || layer >= views.Count)
        {
            throw new ArgumentOutOfRangeException(parameterName, layer, $"Texture {texture.Index} has {views.Count} layers.");
        }

        return views[layer];
    }

    private static VkRect2D ToVk(Rectangle rectangle) =>
        new(rectangle.X, rectangle.Y, (uint)rectangle.Width, (uint)rectangle.Height);
}
