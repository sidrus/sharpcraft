using System.Numerics;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// One value an <see cref="AerialPerspectiveRig"/> reads through the <c>AerialPerspectiveProbe.hlsl</c> compute probe.
/// </summary>
/// <param name="Entry">The probe entry that computes the value.</param>
/// <param name="Direction">The view direction of the integration entry.</param>
/// <param name="Uv">The screen uv of the sample entry.</param>
/// <param name="Distance">The distance from the camera, in meters.</param>
public sealed record AerialPerspectiveQuery(AerialPerspectiveProbeEntry Entry, Vector3 Direction, Vector2 Uv, float Distance)
{
    /// <summary>
    /// Samples the atlas at a screen uv and distance.
    /// </summary>
    public static AerialPerspectiveQuery Sample(Vector2 uv, float distance) =>
        new(AerialPerspectiveProbeEntry.Sample, Vector3.UnitY, uv, distance);

    /// <summary>
    /// Integrates the scattered luminance and the transmittance along a direction over a distance, without the atlas.
    /// </summary>
    public static AerialPerspectiveQuery Integration(Vector3 direction, float distance) =>
        new(AerialPerspectiveProbeEntry.Integration, direction, Vector2.Zero, distance);
}
