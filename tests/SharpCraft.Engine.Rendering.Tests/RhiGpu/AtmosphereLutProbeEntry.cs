namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The compute entries of <c>AtmosphereLutProbe.hlsl</c>.
/// </summary>
public enum AtmosphereLutProbeEntry
{
    /// <summary>
    /// The transmittance LUT at a radius and zenith cosine.
    /// </summary>
    Transmittance,

    /// <summary>
    /// The sky-view LUT along a direction.
    /// </summary>
    SkyView,

    /// <summary>
    /// The direct integration along a direction, times the sun illuminance.
    /// </summary>
    Integration,

    /// <summary>
    /// The horizontal illuminance of the sky-view LUT.
    /// </summary>
    Illuminance,

    /// <summary>
    /// The image-based lighting sky capture along a direction.
    /// </summary>
    Capture
}
