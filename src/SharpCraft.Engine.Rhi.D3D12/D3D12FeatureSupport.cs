using Vortice.Direct3D;
using Vortice.Direct3D12;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// What a created device reports for each capability the backend requires.
/// </summary>
/// <param name="FeatureLevel">The highest supported feature level.</param>
/// <param name="ShaderModel">The highest supported shader model.</param>
/// <param name="ResourceBindingTier">The resource binding tier.</param>
/// <param name="EnhancedBarriers">Whether enhanced barriers are supported.</param>
internal sealed record D3D12FeatureSupport(FeatureLevel FeatureLevel, ShaderModel ShaderModel, ResourceBindingTier ResourceBindingTier, bool EnhancedBarriers);
