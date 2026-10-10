using System.Numerics;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// One value an <see cref="AtmosphereLutRig"/> reads from the atmosphere LUTs.
/// </summary>
/// <param name="Entry">The probe entry that computes the value.</param>
/// <param name="Direction">The view direction of the sky-view, integration, and capture entries.</param>
/// <param name="Radius">The radius of the transmittance entry, in meters from the planet center.</param>
/// <param name="CosZenith">The view zenith cosine of the transmittance entry.</param>
public sealed record AtmosphereLutQuery(AtmosphereLutProbeEntry Entry, Vector3 Direction, float Radius, float CosZenith)
{
    /// <summary>
    /// Reads the transmittance LUT.
    /// </summary>
    public static AtmosphereLutQuery ReadTransmittance(float radius, float cosZenith) =>
        new(AtmosphereLutProbeEntry.Transmittance, Vector3.UnitY, radius, cosZenith);

    /// <summary>
    /// Reads the sky-view LUT along a direction.
    /// </summary>
    public static AtmosphereLutQuery ReadSkyView(Vector3 direction) =>
        new(AtmosphereLutProbeEntry.SkyView, direction, 0.0f, 0.0f);

    /// <summary>
    /// Integrates the scattered luminance along a direction without the sky-view LUT.
    /// </summary>
    public static AtmosphereLutQuery Integrate(Vector3 direction) =>
        new(AtmosphereLutProbeEntry.Integration, direction, 0.0f, 0.0f);

    /// <summary>
    /// Integrates the sky-view LUT over the upper hemisphere into horizontal illuminance.
    /// </summary>
    public static AtmosphereLutQuery IntegrateIlluminance() =>
        new(AtmosphereLutProbeEntry.Illuminance, Vector3.UnitY, 0.0f, 0.0f);

    /// <summary>
    /// Captures the image-based lighting sky along a direction, with a night sky of the given pre-exposed luminance.
    /// </summary>
    public static AtmosphereLutQuery CaptureSky(Vector3 direction, float nightSkyLuminance) =>
        new(AtmosphereLutProbeEntry.Capture, direction, 0.0f, 0.0f) { NightSkyLuminance = nightSkyLuminance };

    /// <summary>
    /// The pre-exposed night sky luminance of the capture entry.
    /// </summary>
    public float NightSkyLuminance { get; init; }
}
