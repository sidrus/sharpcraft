namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The ways a texture may be used.
/// </summary>
[Flags]
public enum TextureUsage
{
    /// <summary>
    /// No usage.
    /// </summary>
    None = 0,

    /// <summary>
    /// Sampled or loaded in shaders.
    /// </summary>
    ShaderResource = 1,

    /// <summary>
    /// Written as a storage texture.
    /// </summary>
    UnorderedAccess = 2,

    /// <summary>
    /// Bound as a color attachment.
    /// </summary>
    RenderTarget = 4,

    /// <summary>
    /// Read by copy commands.
    /// </summary>
    CopySource = 8,

    /// <summary>
    /// Written by copy commands.
    /// </summary>
    CopyDest = 16,

    /// <summary>
    /// Bound as a depth attachment. Only <see cref="Format.D32Float"/> textures may carry it.
    /// </summary>
    DepthStencil = 32
}
