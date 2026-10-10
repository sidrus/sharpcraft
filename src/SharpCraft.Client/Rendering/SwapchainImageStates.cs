using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// Tracks which swapchain images have been presented, so each frame imports its image in the state it was left in.
/// </summary>
public sealed class SwapchainImageStates
{
    /// <summary>
    /// The state every swapchain image leaves the graph in.
    /// </summary>
    public static readonly TextureAccess Presented = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Present);

    private readonly HashSet<TextureHandle> _used = [];

    /// <summary>
    /// Returns the state to import an acquired image with, and records that the image has been used.
    /// </summary>
    /// <param name="image">The acquired swapchain image.</param>
    /// <returns><see cref="TextureLayout.Undefined"/> on the image's first use, which discards its contents, and <see cref="TextureLayout.Present"/> on every later use.</returns>
    public TextureAccess ResolveInitialState(TextureHandle image) =>
        new(BarrierSync.RenderTarget, BarrierAccess.NoAccess, _used.Add(image) ? TextureLayout.Undefined : TextureLayout.Present);
}
