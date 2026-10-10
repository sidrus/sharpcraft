using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Classifies declared uses for the compiler.
/// </summary>
internal static class GraphAccess
{
    private const BarrierAccess Writes = BarrierAccess.RenderTarget | BarrierAccess.DepthStencilWrite | BarrierAccess.UnorderedAccess | BarrierAccess.CopyDest;

    /// <summary>
    /// Whether the access writes the resource.
    /// </summary>
    public static bool IsWrite(BarrierAccess access) => (access & Writes) != BarrierAccess.NoAccess;

    /// <summary>
    /// The mip levels a reference covers.
    /// </summary>
    public static IEnumerable<int> ListMipLevels(TextureRef texture, TextureDesc desc) =>
        texture.MipLevel == TextureRef.AllMips ? Enumerable.Range(0, desc.MipLevels) : [texture.MipLevel];

    /// <summary>
    /// Whether a use depends on the contents left by the subresource's previous writer.
    /// Attachment writes that clear or discard do not.
    /// </summary>
    public static bool KeepsContents(GraphPass pass, GraphTextureUse use) =>
        use.Access.Access switch
        {
            BarrierAccess.RenderTarget => pass.Colors.Any(color => color.Texture == use.Texture.Index && color.MipLevel == use.Texture.MipLevel && color.Load == LoadOp.Load),
            BarrierAccess.DepthStencilWrite => pass.Depth?.Load == LoadOp.Load,
            _ => true
        };
}
