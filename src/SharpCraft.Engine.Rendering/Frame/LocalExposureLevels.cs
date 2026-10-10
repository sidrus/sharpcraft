using SharpCraft.Engine.Rendering.Graph;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The log-luminance levels the output pass reads to apply local exposure.
/// </summary>
/// <param name="Region">The level sampled bicubically as each pixel's region.</param>
/// <param name="Frame">The 1 by 1 level holding the frame's mean log luminance.</param>
public sealed record LocalExposureLevels(TextureRef Region, TextureRef Frame);
