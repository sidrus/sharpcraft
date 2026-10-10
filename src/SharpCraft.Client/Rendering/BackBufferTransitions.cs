using SharpCraft.Engine.Rhi;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// Builds the swapchain image barriers around a frame, discarding each image's contents on its first use.
/// </summary>
public sealed class BackBufferTransitions
{
    private static readonly SubresourceRange _firstMip = new(0, 1);

    private readonly HashSet<TextureHandle> _used = [];

    /// <summary>
    /// Returns the barrier that makes an acquired image writable as a render target.
    /// </summary>
    /// <param name="image">The acquired swapchain image.</param>
    /// <returns>The barrier from <see cref="TextureLayout.Present"/>, or from <see cref="TextureLayout.Undefined"/> with discard on the image's first use.</returns>
    public TextureBarrier ToRenderTarget(TextureHandle image)
    {
        var firstUse = _used.Add(image);

        return new TextureBarrier(
            image,
            BarrierSync.RenderTarget,
            BarrierSync.RenderTarget,
            BarrierAccess.NoAccess,
            BarrierAccess.RenderTarget,
            firstUse ? TextureLayout.Undefined : TextureLayout.Present,
            TextureLayout.RenderTarget,
            _firstMip,
            firstUse);
    }

    /// <summary>
    /// Returns the barrier that hands a rendered image to presentation.
    /// </summary>
    /// <param name="image">The rendered swapchain image.</param>
    /// <returns>The barrier from <see cref="TextureLayout.RenderTarget"/> to <see cref="TextureLayout.Present"/>.</returns>
    public static TextureBarrier ToPresent(TextureHandle image) => new(
        image,
        BarrierSync.RenderTarget,
        BarrierSync.None,
        BarrierAccess.RenderTarget,
        BarrierAccess.NoAccess,
        TextureLayout.RenderTarget,
        TextureLayout.Present,
        _firstMip,
        Discard: false);
}
