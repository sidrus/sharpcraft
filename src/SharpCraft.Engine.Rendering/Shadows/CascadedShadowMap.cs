namespace SharpCraft.Engine.Rendering.Shadows;

/// <summary>
/// Cascaded shadow map (research §8): a single depth <see cref="TextureTarget.Texture2DArray"/>
/// with one layer per cascade. The view frustum is split along Z into N cascades; each cascade is
/// rendered from the sun into its own layer, near cascades getting high effective resolution and
/// far ones covering more area. Conventional (non-reversed) ortho depth per cascade, so the layers
/// keep the classic LEQUAL compare; reversed-Z only applies to the main camera passes.
/// </summary>
public sealed class CascadedShadowMap : IDisposable
{
    private readonly GL _gl;
    private readonly uint _fbo;

    public uint DepthArray
    {
        get;
    }

    /// <summary>Reads <see cref="DepthArray"/> as raw depth instead of a PCF comparison.</summary>
    public uint DepthSampler
    {
        get;
    }

    public uint Size
    {
        get;
    }

    public int CascadeCount
    {
        get;
    }

    public CascadedShadowMap(GL gl, uint size, int cascadeCount)
    {
        _gl = gl;
        Size = size;
        CascadeCount = cascadeCount;

        DepthArray = _gl.CreateTexture(TextureTarget.Texture2DArray);
        _gl.TextureStorage3D(DepthArray, 1, (GLEnum)SizedInternalFormat.DepthComponent32f, size, size, (uint)cascadeCount);

        // Hardware PCF: linear filtering + depth comparison.
        _gl.TextureParameter(DepthArray, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TextureParameter(DepthArray, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TextureParameter(DepthArray, TextureParameterName.TextureCompareMode, (int)TextureCompareMode.CompareRefToTexture);
        _gl.TextureParameter(DepthArray, TextureParameterName.TextureCompareFunc, (int)DepthFunction.Lequal);
        _gl.TextureParameter(DepthArray, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToBorder);
        _gl.TextureParameter(DepthArray, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToBorder);

        // Border = far depth (1.0) so samples outside a cascade read as fully lit, never shadowed.
        Span<float> border = stackalloc float[] { 1.0f, 1.0f, 1.0f, 1.0f };
        unsafe
        {
            fixed (float* p = border)
            {
                _gl.TextureParameter(DepthArray, (GLEnum)TextureParameterName.TextureBorderColor, p);
            }
        }

        DepthSampler = _gl.CreateSampler();
        _gl.SamplerParameter(DepthSampler, SamplerParameterI.MinFilter, (int)TextureMinFilter.Nearest);
        _gl.SamplerParameter(DepthSampler, SamplerParameterI.MagFilter, (int)TextureMagFilter.Nearest);
        _gl.SamplerParameter(DepthSampler, SamplerParameterI.CompareMode, (int)TextureCompareMode.None);
        _gl.SamplerParameter(DepthSampler, SamplerParameterI.WrapS, (int)TextureWrapMode.ClampToBorder);
        _gl.SamplerParameter(DepthSampler, SamplerParameterI.WrapT, (int)TextureWrapMode.ClampToBorder);
        unsafe
        {
            fixed (float* p = border)
            {
                _gl.SamplerParameter(DepthSampler, SamplerParameterF.BorderColor, p);
            }
        }

        _fbo = _gl.CreateFramebuffer();
        _gl.NamedFramebufferDrawBuffer(_fbo, ColorBuffer.None);
        _gl.NamedFramebufferReadBuffer(_fbo, ColorBuffer.None);
        // Attach layer 0 just to validate completeness; the pass re-attaches per cascade.
        _gl.NamedFramebufferTextureLayer(_fbo, (GLEnum)FramebufferAttachment.DepthAttachment, DepthArray, 0, 0);

        var status = (FramebufferStatus)_gl.CheckNamedFramebufferStatus(_fbo, FramebufferTarget.Framebuffer);
        if (status != FramebufferStatus.Complete)
        {
            throw new Exception($"Cascaded shadow map framebuffer is not complete! Status: {status}");
        }
    }

    /// <summary>Bind the FBO and route depth writes into the given cascade layer.</summary>
    public void BindLayer(int cascade)
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.NamedFramebufferTextureLayer(_fbo, (GLEnum)FramebufferAttachment.DepthAttachment, DepthArray, 0, cascade);
        _gl.Viewport(0, 0, Size, Size);
    }

    public void Unbind()
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    public void Dispose()
    {
        _gl.DeleteFramebuffer(_fbo);
        _gl.DeleteSampler(DepthSampler);
        _gl.DeleteTexture(DepthArray);
    }
}