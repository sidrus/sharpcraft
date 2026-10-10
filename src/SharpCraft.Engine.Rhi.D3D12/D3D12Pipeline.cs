using Vortice.Direct3D12;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// A graphics or compute pipeline state object.
/// </summary>
/// <param name="State">The native pipeline state.</param>
/// <param name="IsCompute">Whether the pipeline is a compute pipeline.</param>
internal sealed record D3D12Pipeline(ID3D12PipelineState State, bool IsCompute);
