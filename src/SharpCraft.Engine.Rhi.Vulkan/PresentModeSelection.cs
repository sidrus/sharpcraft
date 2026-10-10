using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// Chooses the swapchain present mode.
/// </summary>
internal static class PresentModeSelection
{
    /// <summary>
    /// Returns the present mode for the VSync setting among the modes the surface offers.
    /// </summary>
    /// <param name="vsync">Whether presentation waits for vertical blank.</param>
    /// <param name="available">The present modes the surface offers.</param>
    public static VkPresentModeKHR Select(bool vsync, IReadOnlyList<VkPresentModeKHR> available)
    {
        if (vsync)
        {
            return VkPresentModeKHR.Fifo;
        }

        if (available.Contains(VkPresentModeKHR.Mailbox))
        {
            return VkPresentModeKHR.Mailbox;
        }

        return available.Contains(VkPresentModeKHR.Immediate) ? VkPresentModeKHR.Immediate : VkPresentModeKHR.Fifo;
    }
}
