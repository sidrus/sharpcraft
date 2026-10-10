using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// Thrown when a Vulkan call returns an error result.
/// </summary>
/// <param name="result">The failing result.</param>
internal sealed class VulkanResultException(VkResult result)
    : Exception($"Vulkan call failed with {result}.")
{
    /// <summary>
    /// The failing result.
    /// </summary>
    public VkResult Result { get; } = result;
}
