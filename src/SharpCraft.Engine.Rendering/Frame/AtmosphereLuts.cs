using SharpCraft.Engine.Rendering.Graph;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The frame's atmosphere lookup tables.
/// </summary>
/// <param name="Transmittance">The transmittance to the top of the atmosphere by radius and view zenith cosine.</param>
/// <param name="MultipleScattering">The multiple-scattering luminance by sun zenith cosine and radius.</param>
/// <param name="SkyView">The pre-exposed sky luminance around the viewer by azimuth from the sun and angle from the horizon.</param>
public sealed record AtmosphereLuts(TextureRef Transmittance, TextureRef MultipleScattering, TextureRef SkyView);
