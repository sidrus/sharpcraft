namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// The two depth stencil views of one layer of a depth-attachment texture.
/// </summary>
/// <param name="Writable">The index of the view that allows depth writes.</param>
/// <param name="ReadOnly">The index of the view created with <c>D3D12_DSV_FLAG_READ_ONLY_DEPTH</c>.</param>
internal sealed record D3D12DepthStencilViews(BindlessIndex Writable, BindlessIndex ReadOnly);
