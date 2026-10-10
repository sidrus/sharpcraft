namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The window a device presents to.
/// </summary>
public interface IPresentationSurface
{
    /// <summary>
    /// The window's <c>HWND</c>, used by Direct3D 12.
    /// </summary>
    nint Win32Handle { get; }

    /// <summary>
    /// The instance extensions Vulkan needs to create a surface for this window.
    /// </summary>
    IReadOnlyList<string> VulkanInstanceExtensions { get; }

    /// <summary>
    /// Creates a Vulkan surface for this window.
    /// </summary>
    /// <param name="instance">The <c>VkInstance</c>.</param>
    /// <returns>The <c>VkSurfaceKHR</c>.</returns>
    ulong CreateVulkanSurface(nint instance);
}
