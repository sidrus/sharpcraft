namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Describes a swapchain over the device's presentation surface.
/// </summary>
/// <param name="Size">The back buffer size in pixels.</param>
/// <param name="VSync">Whether presentation waits for vertical blank.</param>
public sealed record SwapchainDesc(Extent2D Size, bool VSync);
