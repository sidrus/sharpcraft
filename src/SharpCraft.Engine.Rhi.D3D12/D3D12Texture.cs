using Vortice.Direct3D12;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// A device texture and its attachment views, when it has them.
/// </summary>
/// <param name="Resource">The native resource.</param>
/// <param name="Desc">The description it was created from.</param>
/// <param name="RenderTargetView">The index of its view in the render target heap.</param>
/// <param name="DepthStencilViews">Its views in the depth stencil heap, one pair per layer, or none without <see cref="TextureUsage.DepthStencil"/>.</param>
internal sealed record D3D12Texture(ID3D12Resource Resource, TextureDesc Desc, BindlessIndex? RenderTargetView, IReadOnlyList<D3D12DepthStencilViews> DepthStencilViews);
