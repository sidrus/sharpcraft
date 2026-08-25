namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// Photometric constants and conversions shared by every lighting path. All illuminance is lux, all
/// luminance is cd/m², and all luminous flux is lumens.
/// </summary>
public static class Photometry
{
    /// <summary>Reflectance of a photographic middle gray card.</summary>
    public const float MiddleGrayReflectance = 0.18f;

    /// <summary>Angular radius of the solar disk seen from Earth.</summary>
    public const float SunAngularRadiusRadians = 4.6542e-3f;

    /// <summary>Largest finite value a half-precision render target can hold.</summary>
    public const float HalfPrecisionMaxValue = 65504.0f;

    /// <summary>
    /// Brightest pre-exposed luminance a shading pass may write, holding a stop in reserve for the
    /// passes that add in-scatter and bloom back into the same half-precision target.
    /// </summary>
    public const float HalfPrecisionSceneCeiling = HalfPrecisionMaxValue * 0.5f;

    /// <summary>Luminance of the full lunar disk seen from the ground.</summary>
    public const float FullMoonLuminance = 2500.0f;

    /// <summary>Luminance of a moonless, clear night sky.</summary>
    public const float NightSkyLuminance = 1.6e-2f;

    /// <summary>Solid angle subtended by the solar disk.</summary>
    public static readonly float SunSolidAngleSteradians =
        (float)(2.0 * Math.PI * (1.0 - Math.Cos(SunAngularRadiusRadians)));

    /// <summary>Luminance leaving a Lambertian surface under a given illuminance.</summary>
    public static float LambertianLuminance(float illuminanceLux, float cosIncidence, float albedo)
    {
        if (cosIncidence <= 0.0f)
        {
            return 0.0f;
        }

        return illuminanceLux * cosIncidence * albedo / MathF.PI;
    }

    /// <summary>Luminance of the solar disk itself for a given normal illuminance.</summary>
    public static float SunDiskLuminance(float illuminanceLux) => illuminanceLux / SunSolidAngleSteradians;

    /// <summary>Full penumbra width cast by an occluder at the given distance from its receiver.</summary>
    public static float SunPenumbraWidth(float occluderDistance) =>
        2.0f * occluderDistance * MathF.Tan(SunAngularRadiusRadians);

    /// <summary>Luminous intensity of an isotropic point light.</summary>
    public static float PointLightIntensity(float luminousFluxLumens) => luminousFluxLumens / (4.0f * MathF.PI);

    /// <summary>Luminous intensity of a spot light emitting into a cone.</summary>
    public static float SpotLightIntensity(float luminousFluxLumens, float halfAngleRadians) =>
        luminousFluxLumens / (2.0f * MathF.PI * (1.0f - MathF.Cos(halfAngleRadians)));
}
