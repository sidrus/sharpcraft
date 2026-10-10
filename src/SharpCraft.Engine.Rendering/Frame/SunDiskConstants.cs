using System.Numerics;
using SharpCraft.Engine.Rendering.Gpu;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Computes the sun disk's pass constants, or decides the disk is not drawn.
/// </summary>
public static class SunDiskConstants
{
    private const float BillboardDistance = 100.0f;
    private const float HorizonBand = 0.03f;

    /// <summary>
    /// Returns the constants of the sun disk for a pre-exposed sun, or null when the disk is not drawn.
    /// </summary>
    public static SunConstants? Compute(DirectionalLightData? sun)
    {
        if (sun is not { IlluminanceLux: > 0 } light)
        {
            return null;
        }

        var toSun = Vector3.Normalize(-light.Direction);
        if (toSun.Y < -HorizonBand)
        {
            return null;
        }

        return new SunConstants
        {
            ToSun = toSun,
            Luminance = MathF.Min(Photometry.SunDiskLuminance(light.IlluminanceLux), Photometry.HalfPrecisionSceneCeiling),
            Color = light.Color,
            Elevation = toSun.Y,
            ElevationFade = Math.Clamp((toSun.Y + HorizonBand) / HorizonBand, 0.0f, 1.0f),
            Size = BillboardDistance * MathF.Tan(Photometry.SunAngularRadiusRadians)
        };
    }
}
