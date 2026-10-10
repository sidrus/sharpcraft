using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// A texture's native image, its memory, and the view used when it is a color or depth attachment.
/// </summary>
/// <param name="Image">The image.</param>
/// <param name="Allocation">The image's memory, or a null handle for a swapchain image.</param>
/// <param name="AttachmentView">The mip 0 view for color or depth attachments, or a null handle when the texture is neither.</param>
/// <param name="Format">The texel format.</param>
internal sealed record VulkanTexture(VkImage Image, VmaAllocation Allocation, VkImageView AttachmentView, Format Format);
