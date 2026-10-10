using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// Uploads images that HUDs draw and releases them, on whichever graphics API the renderer runs.
/// </summary>
public interface IGuiTextureStore
{
    /// <summary>
    /// Uploads an image into a texture HUDs can draw.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <returns>The texture id to pass to <see cref="IGui.DrawImage"/>.</returns>
    GuiTextureId Upload(RgbaImage image);

    /// <summary>
    /// Releases a texture returned by <see cref="Upload"/>.
    /// </summary>
    /// <param name="texture">The texture id.</param>
    void Release(GuiTextureId texture);
}
