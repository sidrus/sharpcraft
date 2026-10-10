using System.Numerics;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The sun a <see cref="SkyProbe"/> lights the sky with.
/// </summary>
/// <param name="ToSun">The normalized direction toward the sun.</param>
/// <param name="Illuminance">The illuminance applied to every channel.</param>
public sealed record SkySun(Vector3 ToSun, float Illuminance)
{
    /// <summary>
    /// Returns a sun in the XY plane at the given elevation above the horizon.
    /// </summary>
    /// <param name="elevationRadians">The elevation.</param>
    /// <param name="illuminance">The illuminance applied to every channel.</param>
    /// <returns>The sun.</returns>
    public static SkySun AtElevation(float elevationRadians, float illuminance) =>
        new(Vector3.Normalize(new Vector3(MathF.Cos(elevationRadians), MathF.Sin(elevationRadians), 0f)), illuminance);
}
