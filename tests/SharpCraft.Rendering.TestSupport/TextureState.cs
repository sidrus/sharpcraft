using SharpCraft.Engine.Rhi;

namespace SharpCraft.Rendering.TestSupport;

/// <summary>
/// The synchronization scope, access, and layout a texture is in between two barriers.
/// </summary>
/// <param name="Sync">The stages that use the texture.</param>
/// <param name="Access">How those stages use it.</param>
/// <param name="Layout">Its layout.</param>
public readonly record struct TextureState(BarrierSync Sync, BarrierAccess Access, TextureLayout Layout)
{
    /// <summary>
    /// A new texture with undefined contents.
    /// </summary>
    public static TextureState Undefined { get; } = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);

    /// <summary>
    /// A color attachment.
    /// </summary>
    public static TextureState RenderTarget { get; } = new(BarrierSync.RenderTarget, BarrierAccess.RenderTarget, TextureLayout.RenderTarget);

    /// <summary>
    /// A depth attachment that depth tests read and write.
    /// </summary>
    public static TextureState DepthStencilWrite { get; } = new(BarrierSync.DepthStencil, BarrierAccess.DepthStencilWrite, TextureLayout.DepthStencilWrite);

    /// <summary>
    /// A storage texture written by compute shaders.
    /// </summary>
    public static TextureState ComputeWrite { get; } = new(BarrierSync.ComputeShading, BarrierAccess.UnorderedAccess, TextureLayout.UnorderedAccess);

    /// <summary>
    /// A sampled texture read by compute shaders.
    /// </summary>
    public static TextureState ComputeRead { get; } = new(BarrierSync.ComputeShading, BarrierAccess.ShaderResource, TextureLayout.ShaderResource);

    /// <summary>
    /// The source of a copy.
    /// </summary>
    public static TextureState CopySource { get; } = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);

    /// <summary>
    /// The destination of a copy.
    /// </summary>
    public static TextureState CopyDest { get; } = new(BarrierSync.Copy, BarrierAccess.CopyDest, TextureLayout.CopyDest);
}
