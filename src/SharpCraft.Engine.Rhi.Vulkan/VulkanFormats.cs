using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// Maps RHI formats and usages onto Vulkan.
/// </summary>
internal static class VulkanFormats
{
    /// <summary>
    /// Returns the Vulkan format for an RHI format.
    /// </summary>
    public static VkFormat ToVk(Format format) => format switch
    {
        Format.Rgba8Unorm => VkFormat.R8G8B8A8Unorm,
        Format.Rgba8UnormSrgb => VkFormat.R8G8B8A8Srgb,
        Format.Bgra8Unorm => VkFormat.B8G8R8A8Unorm,
        Format.Rgba16Float => VkFormat.R16G16B16A16Sfloat,
        Format.R16Float => VkFormat.R16Sfloat,
        Format.Rg16Float => VkFormat.R16G16Sfloat,
        Format.R32Float => VkFormat.R32Sfloat,
        Format.Rgba32Float => VkFormat.R32G32B32A32Sfloat,
        Format.D32Float => VkFormat.D32Sfloat,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
    };

    /// <summary>
    /// Returns the image view type for an RHI view dimension.
    /// </summary>
    public static VkImageViewType ToVk(TextureViewDimension dimension) => dimension switch
    {
        TextureViewDimension.Texture2D => VkImageViewType.Image2D,
        TextureViewDimension.Texture2DArray => VkImageViewType.Image2DArray,
        TextureViewDimension.Cube => VkImageViewType.ImageCube,
        _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, null)
    };

    /// <summary>
    /// Returns the image aspect a format's views, barriers, and copies address.
    /// </summary>
    public static VkImageAspectFlags ToAspect(Format format) =>
        format == Format.D32Float ? VkImageAspectFlags.Depth : VkImageAspectFlags.Color;

    /// <summary>
    /// Returns the Vulkan image usage for an RHI texture usage.
    /// </summary>
    public static VkImageUsageFlags ToVk(TextureUsage usage)
    {
        var flags = VkImageUsageFlags.None;
        if (usage.HasFlag(TextureUsage.ShaderResource))
        {
            flags |= VkImageUsageFlags.Sampled;
        }

        if (usage.HasFlag(TextureUsage.UnorderedAccess))
        {
            flags |= VkImageUsageFlags.Storage;
        }

        if (usage.HasFlag(TextureUsage.RenderTarget))
        {
            flags |= VkImageUsageFlags.ColorAttachment;
        }

        if (usage.HasFlag(TextureUsage.CopySource))
        {
            flags |= VkImageUsageFlags.TransferSrc;
        }

        if (usage.HasFlag(TextureUsage.CopyDest))
        {
            flags |= VkImageUsageFlags.TransferDst;
        }

        if (usage.HasFlag(TextureUsage.DepthStencil))
        {
            flags |= VkImageUsageFlags.DepthStencilAttachment;
        }

        return flags;
    }

    /// <summary>
    /// Returns the Vulkan buffer usage for an RHI buffer usage.
    /// </summary>
    public static VkBufferUsageFlags ToVk(BufferUsage usage)
    {
        var flags = VkBufferUsageFlags.None;
        if (usage.HasFlag(BufferUsage.ShaderResource) || usage.HasFlag(BufferUsage.UnorderedAccess))
        {
            flags |= VkBufferUsageFlags.StorageBuffer;
        }

        if (usage.HasFlag(BufferUsage.Index))
        {
            flags |= VkBufferUsageFlags.IndexBuffer;
        }

        if (usage.HasFlag(BufferUsage.CopySource))
        {
            flags |= VkBufferUsageFlags.TransferSrc;
        }

        if (usage.HasFlag(BufferUsage.CopyDest))
        {
            flags |= VkBufferUsageFlags.TransferDst;
        }

        return flags;
    }

    /// <summary>
    /// Returns the Vulkan load operation for an RHI load operation.
    /// </summary>
    public static VkAttachmentLoadOp ToVk(LoadOp load) => load switch
    {
        LoadOp.Load => VkAttachmentLoadOp.Load,
        LoadOp.Clear => VkAttachmentLoadOp.Clear,
        LoadOp.DontCare => VkAttachmentLoadOp.DontCare,
        _ => throw new ArgumentOutOfRangeException(nameof(load), load, null)
    };

    /// <summary>
    /// Returns the Vulkan store operation for an RHI store operation.
    /// </summary>
    public static VkAttachmentStoreOp ToVk(StoreOp store) => store switch
    {
        StoreOp.Store => VkAttachmentStoreOp.Store,
        StoreOp.DontCare => VkAttachmentStoreOp.DontCare,
        _ => throw new ArgumentOutOfRangeException(nameof(store), store, null)
    };

    /// <summary>
    /// Returns the Vulkan compare operation for a reversed-Z depth comparison.
    /// </summary>
    public static VkCompareOp ToVk(DepthCompare compare) => compare switch
    {
        DepthCompare.Greater => VkCompareOp.Greater,
        DepthCompare.GreaterEqual => VkCompareOp.GreaterOrEqual,
        _ => throw new ArgumentOutOfRangeException(nameof(compare), compare, null)
    };

    /// <summary>
    /// Returns the Vulkan index type for an RHI index format.
    /// </summary>
    public static VkIndexType ToVk(IndexFormat format) => format switch
    {
        IndexFormat.UInt16 => VkIndexType.Uint16,
        IndexFormat.UInt32 => VkIndexType.Uint32,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
    };
}
