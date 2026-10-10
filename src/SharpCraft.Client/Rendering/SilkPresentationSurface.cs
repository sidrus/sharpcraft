using SharpCraft.Engine.Rhi;
using Silk.NET.Core.Contexts;
using Silk.NET.Core.Native;
using Silk.NET.Windowing;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// Presents to an initialized Silk.NET window created with <see cref="GraphicsAPI.None"/>, or with <see cref="GraphicsAPI.DefaultVulkan"/> when Vulkan may present to it.
/// </summary>
/// <param name="window">The initialized window.</param>
public sealed unsafe class SilkPresentationSurface(IWindow window) : IPresentationSurface
{
    /// <inheritdoc />
    /// <exception cref="PlatformNotSupportedException">The window is not a Win32 window.</exception>
    public nint Win32Handle => window.Native?.Win32?.Hwnd
        ?? throw new PlatformNotSupportedException("The window has no Win32 handle.");

    /// <inheritdoc />
    public IReadOnlyList<string> VulkanInstanceExtensions
    {
        get
        {
            var names = VkSurface.GetRequiredExtensions(out var count);
            var extensions = new string[count];
            for (var i = 0; i < extensions.Length; i++)
            {
                extensions[i] = SilkMarshal.PtrToString((nint)names[i])
                    ?? throw new InvalidOperationException("The window reported a null Vulkan instance extension name.");
            }

            return extensions;
        }
    }

    /// <inheritdoc />
    public ulong CreateVulkanSurface(nint instance) =>
        VkSurface.Create<byte>(new VkHandle(instance), null).Handle;

    private IVkSurface VkSurface => window.VkSurface
        ?? throw new PlatformNotSupportedException("The window cannot create a Vulkan surface.");
}
