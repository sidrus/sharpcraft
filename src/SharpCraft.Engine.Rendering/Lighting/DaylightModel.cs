namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// Clear-sky daylight illuminance as a function of solar elevation. Direct sunlight follows
/// Kasten-Young air mass through an atmosphere of fixed optical depth, and the sky receives what the
/// beam loses to scattering.
/// </summary>
public static class DaylightModel
{
    /// <summary>Solar illuminance above the atmosphere.</summary>
    public const float ExtraterrestrialIlluminanceLux = 128000.0f;

    /// <summary>Vertical optical depth of a clear atmosphere.</summary>
    public const float ClearSkyOpticalDepth = 0.21f;

    /// <summary>Sky illuminance on level ground with the sun on the horizon.</summary>
    public const float HorizonDiffuseIlluminanceLux = 400.0f;

    /// <summary>Illuminance from the moon, stars, and airglow once twilight has ended.</summary>
    public const float NightSkyIlluminanceLux = 0.05f;

    private const float TwilightDecadesPerDegree = 0.35f;

    /// <summary>Direct sunlight measured on a surface facing the sun.</summary>
    public static float DirectNormalIlluminance(float sunElevationRadians)
    {
        if (sunElevationRadians < 0.0f)
        {
            return 0.0f;
        }

        return ExtraterrestrialIlluminanceLux * MathF.Exp(-ClearSkyOpticalDepth * AirMass(sunElevationRadians));
    }

    /// <summary>Direct sunlight measured on level ground.</summary>
    public static float DirectHorizontalIlluminance(float sunElevationRadians) =>
        DirectNormalIlluminance(sunElevationRadians) * MathF.Max(MathF.Sin(sunElevationRadians), 0.0f);

    /// <summary>Skylight measured on level ground.</summary>
    public static float DiffuseHorizontalIlluminance(float sunElevationRadians)
    {
        if (sunElevationRadians < 0.0f)
        {
            var twilight = HorizonDiffuseIlluminanceLux
                * MathF.Pow(10.0f, TwilightDecadesPerDegree * float.RadiansToDegrees(sunElevationRadians));

            return MathF.Max(twilight, NightSkyIlluminanceLux);
        }

        var scattered = ExtraterrestrialIlluminanceLux * MathF.Sin(sunElevationRadians) * 0.5f
            * (1.0f - MathF.Exp(-ClearSkyOpticalDepth * AirMass(sunElevationRadians)));

        return MathF.Max(scattered, HorizonDiffuseIlluminanceLux);
    }

    /// <summary>Total daylight measured on level ground.</summary>
    public static float HorizontalIlluminance(float sunElevationRadians) =>
        DirectHorizontalIlluminance(sunElevationRadians) + DiffuseHorizontalIlluminance(sunElevationRadians);

    /// <summary>
    /// Exposure applied at shading time so physical luminance fits a half-precision target. Consumers
    /// divide it back out wherever absolute luminance is needed.
    /// </summary>
    public static float PreExposure(float sunElevationRadians)
    {
        var metered = PhysicalCamera.ExposureFromAverageLuminance(
            Photometry.LambertianLuminance(
                HorizontalIlluminance(sunElevationRadians),
                cosIncidence: 1.0f,
                albedo: Photometry.MiddleGrayReflectance));

        var directNormal = DirectNormalIlluminance(sunElevationRadians);

        if (directNormal <= 0.0f)
        {
            return metered;
        }

        var diskCeiling = Photometry.HalfPrecisionMaxValue * Photometry.SunSolidAngleSteradians / directNormal;

        return MathF.Min(metered, diskCeiling);
    }

    private static float AirMass(float sunElevationRadians)
    {
        var elevationDegrees = float.RadiansToDegrees(sunElevationRadians);

        return 1.0f / (MathF.Sin(sunElevationRadians) + 0.50572f * MathF.Pow(elevationDegrees + 6.07995f, -1.6364f));
    }
}
