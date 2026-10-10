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
    /// The layers a reference covers.
    /// </summary>
    public static IEnumerable<int> ListLayers(TextureRef texture, TextureDesc desc) =>
        texture.Layer == TextureRef.AllLayers ? Enumerable.Range(0, desc.ArrayLayers) : [texture.Layer];

    /// <summary>
    /// The subresources a reference covers, layer by layer and mip by mip within each layer.
    /// </summary>
    public static IEnumerable<Subresource> ListSubresources(TextureRef texture, TextureDesc desc) =>
        ListLayers(texture, desc).SelectMany(layer => ListMipLevels(texture, desc).Select(mip => new Subresource(mip, layer)));

    /// <summary>
    /// The number of subresources in a texture.
    /// </summary>
    public static int CountSubresources(TextureDesc desc) => desc.MipLevels * desc.ArrayLayers;

    /// <summary>
    /// The flat index of a subresource, <c>layer * MipLevels + mip</c>.
    /// </summary>
    public static int ToSubresourceIndex(Subresource subresource, TextureDesc desc) => (subresource.Layer * desc.MipLevels) + subresource.Mip;

    /// <summary>
    /// Whether a use depends on the contents left by the subresource's previous writer.
    /// Attachment writes that clear or discard do not.
    /// </summary>
    public static bool KeepsContents(GraphPass pass, GraphTextureUse use) =>
        use.Access.Access switch
        {
            BarrierAccess.RenderTarget => pass.Colors.Any(color => color.Texture == use.Texture.Index
                && color.MipLevel == use.Texture.MipLevel
                && color.Layer == use.Texture.Layer
                && color.Load == LoadOp.Load),
            BarrierAccess.DepthStencilWrite => pass.Depth?.Load == LoadOp.Load,
            _ => true
        };
}
