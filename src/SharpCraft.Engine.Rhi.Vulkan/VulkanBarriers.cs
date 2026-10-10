using Vortice.Vulkan;
using static Vortice.Vulkan.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// Maps RHI barrier terms onto Vulkan synchronization2.
/// </summary>
internal static class VulkanBarriers
{
    private static readonly (BarrierSync Sync, VkPipelineStageFlags2 Stages)[] _stages =
    [
        (BarrierSync.IndexInput, VkPipelineStageFlags2.IndexInput),
        (BarrierSync.VertexShading, VkPipelineStageFlags2.VertexShader),
        (BarrierSync.PixelShading, VkPipelineStageFlags2.FragmentShader),
        (BarrierSync.DepthStencil, VkPipelineStageFlags2.EarlyFragmentTests | VkPipelineStageFlags2.LateFragmentTests),
        (BarrierSync.RenderTarget, VkPipelineStageFlags2.ColorAttachmentOutput),
        (BarrierSync.ComputeShading, VkPipelineStageFlags2.ComputeShader),
        (BarrierSync.Copy, VkPipelineStageFlags2.Copy),
        (BarrierSync.ExecuteIndirect, VkPipelineStageFlags2.DrawIndirect),
        (BarrierSync.All, VkPipelineStageFlags2.AllCommands)
    ];

    private static readonly (BarrierAccess Access, VkAccessFlags2 Flags)[] _accesses =
    [
        (BarrierAccess.ConstantBuffer, VkAccessFlags2.UniformRead),
        (BarrierAccess.IndexBuffer, VkAccessFlags2.IndexRead),
        (BarrierAccess.ShaderResource, VkAccessFlags2.ShaderSampledRead | VkAccessFlags2.ShaderStorageRead),
        (BarrierAccess.UnorderedAccess, VkAccessFlags2.ShaderStorageRead | VkAccessFlags2.ShaderStorageWrite),
        (BarrierAccess.RenderTarget, VkAccessFlags2.ColorAttachmentRead | VkAccessFlags2.ColorAttachmentWrite),
        (BarrierAccess.DepthStencilRead, VkAccessFlags2.DepthStencilAttachmentRead),
        (BarrierAccess.DepthStencilWrite, VkAccessFlags2.DepthStencilAttachmentRead | VkAccessFlags2.DepthStencilAttachmentWrite),
        (BarrierAccess.CopySource, VkAccessFlags2.TransferRead),
        (BarrierAccess.CopyDest, VkAccessFlags2.TransferWrite),
        (BarrierAccess.IndirectArgument, VkAccessFlags2.IndirectCommandRead)
    ];

    /// <summary>
    /// Returns the pipeline stages for an RHI synchronization scope.
    /// </summary>
    public static VkPipelineStageFlags2 ToVk(BarrierSync sync)
    {
        var stages = VkPipelineStageFlags2.None;
        foreach (var (flag, mapped) in _stages)
        {
            if (sync.HasFlag(flag))
            {
                stages |= mapped;
            }
        }

        return stages;
    }

    /// <summary>
    /// Returns the access flags for an RHI access scope.
    /// </summary>
    public static VkAccessFlags2 ToVk(BarrierAccess access)
    {
        var flags = VkAccessFlags2.None;
        foreach (var (flag, mapped) in _accesses)
        {
            if (access.HasFlag(flag))
            {
                flags |= mapped;
            }
        }

        return flags;
    }

    /// <summary>
    /// Returns the image layout for an RHI texture layout.
    /// </summary>
    public static VkImageLayout ToVk(TextureLayout layout) => layout switch
    {
        TextureLayout.Undefined => VkImageLayout.Undefined,
        TextureLayout.Present => VkImageLayout.PresentSrcKHR,
        TextureLayout.RenderTarget => VkImageLayout.ColorAttachmentOptimal,
        TextureLayout.DepthStencilWrite => VkImageLayout.DepthAttachmentOptimal,
        TextureLayout.DepthStencilRead => VkImageLayout.DepthReadOnlyOptimal,
        TextureLayout.ShaderResource => VkImageLayout.ShaderReadOnlyOptimal,
        TextureLayout.UnorderedAccess => VkImageLayout.General,
        TextureLayout.CopySource => VkImageLayout.TransferSrcOptimal,
        TextureLayout.CopyDest => VkImageLayout.TransferDstOptimal,
        _ => throw new ArgumentOutOfRangeException(nameof(layout), layout, null)
    };

    /// <summary>
    /// Returns the global memory barrier for an RHI global barrier.
    /// </summary>
    public static VkMemoryBarrier2 ToVk(GlobalBarrier barrier) => new()
    {
        srcStageMask = ToVk(barrier.SyncBefore),
        dstStageMask = ToVk(barrier.SyncAfter),
        srcAccessMask = ToVk(barrier.AccessBefore),
        dstAccessMask = ToVk(barrier.AccessAfter)
    };

    /// <summary>
    /// Returns the buffer memory barrier for an RHI buffer barrier over a native buffer.
    /// </summary>
    public static VkBufferMemoryBarrier2 ToVk(BufferBarrier barrier, VkBuffer buffer) => new()
    {
        srcStageMask = ToVk(barrier.SyncBefore),
        dstStageMask = ToVk(barrier.SyncAfter),
        srcAccessMask = ToVk(barrier.AccessBefore),
        dstAccessMask = ToVk(barrier.AccessAfter),
        srcQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED,
        dstQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED,
        buffer = buffer,
        offset = 0,
        size = VK_WHOLE_SIZE
    };

    /// <summary>
    /// Returns the image memory barrier for an RHI texture barrier over a native texture.
    /// A barrier with no source stages waits for every earlier command, including earlier submissions.
    /// </summary>
    public static VkImageMemoryBarrier2 ToVk(TextureBarrier barrier, VulkanTexture texture) => new()
    {
        srcStageMask = barrier.SyncBefore == BarrierSync.None ? VkPipelineStageFlags2.AllCommands : ToVk(barrier.SyncBefore),
        dstStageMask = ToVk(barrier.SyncAfter),
        srcAccessMask = ToVk(barrier.AccessBefore),
        dstAccessMask = ToVk(barrier.AccessAfter),
        oldLayout = barrier.Discard ? VkImageLayout.Undefined : ToVk(barrier.LayoutBefore),
        newLayout = ToVk(barrier.LayoutAfter),
        srcQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED,
        dstQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED,
        image = texture.Image,
        subresourceRange = new VkImageSubresourceRange(
            VulkanFormats.ToAspect(texture.Desc.Format),
            (uint)barrier.Range.FirstMip,
            (uint)barrier.Range.MipCount,
            (uint)barrier.Range.FirstLayer,
            (uint)barrier.Range.LayerCount)
    };
}
