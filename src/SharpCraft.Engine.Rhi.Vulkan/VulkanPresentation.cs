using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// The semaphores that order a frame's submission between a swapchain acquire and its present.
/// </summary>
/// <param name="ImageAcquired">Signaled by the acquire; the submission waits on it.</param>
/// <param name="RenderFinished">Signaled by the submission; the present waits on it.</param>
internal readonly record struct VulkanPresentation(VkSemaphore ImageAcquired, VkSemaphore RenderFinished);
