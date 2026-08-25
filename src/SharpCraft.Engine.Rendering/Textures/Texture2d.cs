using StbImageSharp;

namespace SharpCraft.Engine.Rendering.Textures;

public sealed class Texture2D : IDisposable
{
    private readonly GL _gl;
    private readonly uint _handle;

    /// <summary>
    /// Gets the OpenGL texture name, for APIs that take a raw texture id.
    /// </summary>
    public uint Handle => _handle;

    public unsafe Texture2D(GL gl, string path, InternalFormat format = InternalFormat.Rgba)
    {
        _gl = gl;
        _handle = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _handle);

        using var stream = File.OpenRead(path);
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);

        fixed (byte* ptr = image.Data)
        {
            _gl.TexImage2D(TextureTarget.Texture2D, 0, format, (uint)image.Width, (uint)image.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, ptr);
        }

        SetupParameters();
    }

    public unsafe Texture2D(GL gl, int width, int height, byte[] data, InternalFormat format = InternalFormat.Rgba)
    {
        _gl = gl;
        _handle = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _handle);

        fixed (byte* ptr = data)
        {
            _gl.TexImage2D(TextureTarget.Texture2D, 0, format, (uint)width, (uint)height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, ptr);
        }

        SetupParameters();
    }

    private void SetupParameters()
    {
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
    }

    public void Bind(TextureUnit unit = TextureUnit.Texture0)
    {
        _gl.ActiveTexture(unit);
        _gl.BindTexture(TextureTarget.Texture2D, _handle);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    private void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                // Dispose managed state (none)
            }

            _gl.DeleteTexture(_handle);
            _disposed = true;
        }
    }

    ~Texture2D()
    {
        Dispose(false);
    }

    private bool _disposed;
}