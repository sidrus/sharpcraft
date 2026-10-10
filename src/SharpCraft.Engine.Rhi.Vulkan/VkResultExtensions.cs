using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// Turns Vulkan error results into exceptions.
/// </summary>
internal static class VkResultExtensions
{
    /// <summary>
    /// Throws when the result is an error.
    /// </summary>
    /// <exception cref="VulkanResultException">The result is negative.</exception>
    public static void Check(this VkResult result)
    {
        if (result < VkResult.Success)
        {
            throw new VulkanResultException(result);
        }
    }
}
