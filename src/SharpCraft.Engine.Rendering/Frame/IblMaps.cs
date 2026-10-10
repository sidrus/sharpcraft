using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The baked image-based lighting maps as the shading passes read them.
/// </summary>
/// <param name="Irradiance">The sampled view of the irradiance cube.</param>
/// <param name="Prefilter">The sampled view of the prefiltered specular cube.</param>
/// <param name="Dfg">The sampled view of the DFG lookup texture.</param>
/// <param name="PrefilterMipCount">The number of mips in the prefiltered cube.</param>
/// <param name="BakedPreExposure">The pre-exposure the cubes hold this frame, or 0 before the first bake.</param>
public sealed record IblMaps(BindlessIndex Irradiance, BindlessIndex Prefilter, BindlessIndex Dfg, int PrefilterMipCount, float BakedPreExposure);
