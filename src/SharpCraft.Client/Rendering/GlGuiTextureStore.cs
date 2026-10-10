using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Sdk.UI;
using Silk.NET.OpenGL;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// Stores GUI textures as OpenGL textures with linear filtering and clamped edges.
/// Call on the thread that owns the GL context.
/// </summary>
/// <param name="gl">The GL context.</param>
public sealed class GlGuiTextureStore(GL gl) : IGuiTextureStore
{
    /// <inheritdoc />
    public GuiTextureId Upload(RgbaImage image)
    {
        var handle = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, handle);

        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);

        unsafe
        {
            fixed (byte* pixels = image.Pixels)
            {
                gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba, (uint)image.Width, (uint)image.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, pixels);
            }
        }

        return new GuiTextureId((nint)handle);
    }

    /// <inheritdoc />
    public void Release(GuiTextureId texture)
    {
        gl.DeleteTexture((uint)texture.Value);
    }
}
