namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The memory layout a texture is in for its next use.
/// </summary>
public enum TextureLayout
{
    /// <summary>
    /// Contents are undefined.
    /// </summary>
    Undefined,

    /// <summary>
    /// Ready to present.
    /// </summary>
    Present,

    /// <summary>
    /// Bound as a color attachment.
    /// </summary>
    RenderTarget,

    /// <summary>
    /// Bound as a writable depth attachment.
    /// </summary>
    DepthStencilWrite,

    /// <summary>
    /// Bound as a read-only depth attachment or sampled as depth.
    /// </summary>
    DepthStencilRead,

    /// <summary>
    /// Sampled or loaded in shaders.
    /// </summary>
    ShaderResource,

    /// <summary>
    /// Read and written as a storage texture.
    /// </summary>
    UnorderedAccess,

    /// <summary>
    /// Read by copy commands.
    /// </summary>
    CopySource,

    /// <summary>
    /// Written by copy commands.
    /// </summary>
    CopyDest
}
