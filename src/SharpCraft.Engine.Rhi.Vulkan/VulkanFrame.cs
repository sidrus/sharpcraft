using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// The command pool and command list of one frame in flight.
/// </summary>
/// <param name="Pool">The command pool, reset when the frame slot is reused.</param>
/// <param name="Commands">The command list recording into the pool's command buffer.</param>
internal sealed record VulkanFrame(VkCommandPool Pool, VulkanCommandList Commands);
