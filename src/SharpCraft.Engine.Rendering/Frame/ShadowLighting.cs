using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The sun's cascaded shadow map as the shading passes read it.
/// </summary>
/// <param name="Cascades">The reversed-depth cascades from <see cref="ShadowCascades.ComputeReversedDepth"/>.</param>
/// <param name="Map">The sampled view of the cascade texture array.</param>
public sealed record ShadowLighting(ShadowCascades.Result Cascades, BindlessIndex Map);
