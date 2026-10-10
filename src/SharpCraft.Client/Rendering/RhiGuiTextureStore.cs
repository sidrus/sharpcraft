using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// Stores GUI textures as sampled RHI textures whose ids are their bindless view indices.
/// </summary>
/// <param name="device">The device that owns the textures.</param>
public sealed class RhiGuiTextureStore(IGpuDevice device) : IGuiTextureStore
{
    private readonly TextureUploader _uploader = new(device);
    private readonly Dictionary<GuiTextureId, UploadedTexture> _textures = [];

    /// <summary>
    /// The open frame's command list that uploads record into, or <see langword="null"/> between frames.
    /// </summary>
    public ICommandList? Commands
    {
        get; set;
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">No frame is open.</exception>
    public GuiTextureId Upload(RgbaImage image)
    {
        var commands = Commands ?? throw new InvalidOperationException("GUI textures upload only while a frame is open.");
        var uploaded = _uploader.Upload(commands, image);
        var id = new GuiTextureId(ImGuiRenderer.ToTextureId(uploaded.View));
        _textures.Add(id, uploaded);
        return id;
    }

    /// <inheritdoc />
    /// <exception cref="KeyNotFoundException">The texture was not uploaded by this store or was already released.</exception>
    public void Release(GuiTextureId texture)
    {
        if (!_textures.Remove(texture, out var uploaded))
        {
            throw new KeyNotFoundException($"GUI texture {texture.Value} is not in the store.");
        }

        device.Release(uploaded.View);
        device.Release(uploaded.Texture);
    }
}
