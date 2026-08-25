namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// Maps scene luminance to display-referred values through a photographic exposure model. Exposure is
/// derived from EV100 and applied exactly once per frame.
/// </summary>
public static class PhysicalCamera
{
    /// <summary>Reflected-light meter calibration constant, as used by Canon, Nikon, and Sekonic.</summary>
    public const float ReflectedLightMeterCalibration = 12.5f;

    /// <summary>Lens and vignetting attenuation.</summary>
    public const float LensAttenuation = 0.65f;

    /// <summary>Saturation-based sensitivity constant.</summary>
    public const float SaturationSpeedConstant = 78.0f;

    /// <summary>Sensitivity that EV100 is defined against.</summary>
    public const float StandardSensitivity = 100.0f;

    /// <summary>Brightest exposure permitted, which bounds how far night is lifted.</summary>
    public const float MinEv100 = -6.0f;

    /// <summary>Darkest exposure permitted, which bounds how far direct sun is pulled down.</summary>
    public const float MaxEv100 = 17.0f;

    /// <summary>EV100 for an explicit aperture, shutter, and sensitivity.</summary>
    public static float Ev100FromCameraSettings(float aperture, float shutterSeconds, float sensitivity) =>
        MathF.Log2(aperture * aperture / shutterSeconds * (StandardSensitivity / sensitivity));

    /// <summary>EV100 a reflected-light meter reports for a scene of the given average luminance.</summary>
    public static float Ev100FromAverageLuminance(float averageLuminance) =>
        MathF.Log2(MathF.Max(averageLuminance, 1e-9f) * StandardSensitivity / ReflectedLightMeterCalibration);

    /// <summary>Scene luminance that saturates the sensor at the given EV100.</summary>
    public static float MaxLuminanceFromEv100(float ev100) =>
        SaturationSpeedConstant / (LensAttenuation * StandardSensitivity) * MathF.Pow(2.0f, ev100);

    /// <summary>Multiplier that maps saturating luminance to one.</summary>
    public static float ExposureFromEv100(float ev100) => 1.0f / MaxLuminanceFromEv100(ev100);

    /// <summary>Exposure for a metered scene, bounded by the EV100 limits.</summary>
    public static float ExposureFromAverageLuminance(float averageLuminance) =>
        ExposureFromEv100(Math.Clamp(Ev100FromAverageLuminance(averageLuminance), MinEv100, MaxEv100));
}
