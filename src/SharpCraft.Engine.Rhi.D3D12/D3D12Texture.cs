using Vortice.Direct3D12;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// A device texture and its attachment view, when it has one.
/// </summary>
/// <param name="Resource">The native resource.</param>
/// <param name="Desc">The description it was created from.</param>
/// <param name="RenderTargetView">The index of its view in the render target heap.</param>
/// <param name="DepthStencilView">The index of its view in the depth stencil heap.</param>
internal sealed record D3D12Texture(ID3D12Resource Resource, TextureDesc Desc, BindlessIndex? RenderTargetView, BindlessIndex? DepthStencilView);
