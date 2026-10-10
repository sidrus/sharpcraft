namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The compute entries of <c>AerialPerspectiveProbe.hlsl</c>.
/// </summary>
public enum AerialPerspectiveProbeEntry
{
    /// <summary>
    /// <c>SampleAerialPerspective</c> at a screen uv and distance.
    /// </summary>
    Sample,

    /// <summary>
    /// The direct integration from the viewer along a direction over a distance, times the sun illuminance, with the mean transmittance in alpha.
    /// </summary>
    Integration
}
