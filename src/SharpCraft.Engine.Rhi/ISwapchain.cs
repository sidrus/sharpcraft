namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The back buffers presented to the device's surface.
/// </summary>
public interface ISwapchain : IDisposable
{
    /// <summary>
    /// The back buffer format.
    /// </summary>
    Format Format { get; }

    /// <summary>
    /// The back buffer size in pixels.
    /// </summary>
    Extent2D Size { get; }

    /// <summary>
    /// Whether presentation waits for vertical blank.
    /// </summary>
    bool VSync { get; set; }

    /// <summary>
    /// Acquires the back buffer for the current frame.
    /// </summary>
    /// <returns>The back buffer texture.</returns>
    TextureHandle AcquireNextImage();

    /// <summary>
    /// Presents the acquired back buffer.
    /// </summary>
    void Present();

    /// <summary>
    /// Resizes the back buffers.
    /// </summary>
    /// <param name="size">The new size in pixels.</param>
    void Resize(Extent2D size);
}
