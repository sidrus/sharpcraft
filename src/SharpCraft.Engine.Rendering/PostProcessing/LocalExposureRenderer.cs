using SharpCraft.Engine.Rendering.Shaders;
using System.Numerics;

namespace SharpCraft.Engine.Rendering.PostProcessing;

/// <summary>
/// Builds the base layer for local tone mapping (research §5.2): a half-resolution log-luminance
/// image of the resolved HDR scene with a full mip chain. The output transform samples a coarse mip
/// as each pixel's neighborhood luminance and the last mip as the frame average, then exposes each
/// region toward that average. Averaging in the log domain is what keeps a small bright feature
/// from dominating a region the way a linear-domain blur would.
/// </summary>
public sealed class LocalExposureRenderer : IDisposable
{
    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    private readonly FullscreenQuad _quad;
    private readonly ColorTarget _target;
    private bool _disposed;

    /// <summary>Gets the mip level count of the most recently rendered base layer.</summary>
    public int MipLevels => _target.MipLevels;

    public LocalExposureRenderer(GL gl)
    {
        _gl = gl;
        _shader = new ShaderProgram(gl, Shaders.Shaders.UnderwaterVertex, Shaders.Shaders.LogLuminanceFragment);
        _quad = new FullscreenQuad(gl);
        _target = new ColorTarget(gl, SizedInternalFormat.R16f, mipmapped: true);
    }

    /// <summary>Renders the log-luminance pyramid from the resolved HDR scene. Returns its texture handle.</summary>
    public uint Render(uint hdrTexture, int width, int height)
    {
        var halfWidth = Math.Max(1, width / 2);
        var halfHeight = Math.Max(1, height / 2);

        _target.EnsureSize(halfWidth, halfHeight);
        _target.Bind();
        _gl.Viewport(0, 0, (uint)halfWidth, (uint)halfHeight);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.Blend);

        _shader.Use();
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, hdrTexture);
        _shader.SetUniform("hdrTexture", 0);
        _shader.SetUniform("sourceTexelSize", new Vector2(1.0f / width, 1.0f / height));

        _quad.Draw();
        _target.GenerateMips();

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _gl.Enable(EnableCap.DepthTest);
        return _target.Texture;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _shader.Dispose();
        _quad.Dispose();
        _target.Dispose();
        _disposed = true;
    }
}
