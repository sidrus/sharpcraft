namespace SharpCraft.Engine.Rendering;

/// <summary>
/// A resize-aware, single-color-attachment framebuffer (no depth), used by post-process passes that
/// render to one texture. Centralizes the FBO + texture allocation and the linear/clamp sampler
/// setup those passes previously each hand-rolled. When <paramref name="mipmapped"/> is set the
/// texture carries a full mip chain that <see cref="GenerateMips"/> fills after rendering.
/// </summary>
public sealed class ColorTarget(GL gl, SizedInternalFormat format, bool mipmapped = false) : IDisposable
{
    private uint _fbo;
    private int _width;
    private int _height;
    private bool _disposed;

    /// <summary>Gets the color texture handle (valid after <see cref="EnsureSize"/>).</summary>
    public uint Texture
    {
        get;
        private set;
    }

    /// <summary>Gets the number of mip levels the texture was allocated with.</summary>
    public int MipLevels
    {
        get;
        private set;
    }

    /// <summary>Ensures the target exists at the given size, reallocating only when the size changes.</summary>
    public void EnsureSize(int width, int height)
    {
        if (_fbo != 0 && _width == width && _height == height)
        {
            return;
        }

        DeleteResources();

        MipLevels = mipmapped ? LevelsFor(width, height) : 1;

        Texture = gl.CreateTexture(TextureTarget.Texture2D);
        gl.TextureStorage2D(Texture, (uint)MipLevels, format, (uint)width, (uint)height);
        gl.TextureParameter(Texture, TextureParameterName.TextureMinFilter,
            (int)(mipmapped ? TextureMinFilter.LinearMipmapLinear : TextureMinFilter.Linear));
        gl.TextureParameter(Texture, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TextureParameter(Texture, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TextureParameter(Texture, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

        _fbo = gl.CreateFramebuffer();
        gl.NamedFramebufferTexture(_fbo, FramebufferAttachment.ColorAttachment0, Texture, 0);
        gl.NamedFramebufferDrawBuffer(_fbo, ColorBuffer.ColorAttachment0);

        _width = width;
        _height = height;
    }

    /// <summary>Binds this target's framebuffer for rendering.</summary>
    public void Bind()
    {
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
    }

    /// <summary>Fills the mip chain from the rendered level 0. No-op for a non-mipmapped target.</summary>
    public void GenerateMips()
    {
        if (mipmapped && Texture != 0)
        {
            gl.GenerateTextureMipmap(Texture);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        DeleteResources();
        _disposed = true;
    }

    private static int LevelsFor(int width, int height)
    {
        return 1 + (int)MathF.Floor(MathF.Log2(Math.Max(width, height)));
    }

    private void DeleteResources()
    {
        if (_fbo != 0)
        {
            gl.DeleteFramebuffer(_fbo);
            gl.DeleteTexture(Texture);
            _fbo = 0;
        }
    }
}
