using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// A texture's native image, its memory, and the views used when it is a color or depth attachment.
/// </summary>
/// <param name="Image">The image.</param>
/// <param name="Allocation">The image's memory, or a null handle for a swapchain image.</param>
/// <param name="AttachmentViews">The mip 0 attachment view of each layer, or none when the texture is neither a color nor a depth attachment.</param>
/// <param name="Desc">The description it was created from.</param>
internal sealed record VulkanTexture(VkImage Image, VmaAllocation Allocation, IReadOnlyList<VkImageView> AttachmentViews, TextureDesc Desc);
