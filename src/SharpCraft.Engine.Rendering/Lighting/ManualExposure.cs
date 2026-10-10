namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// Physical-camera exposure metered from the daylight model, used until histogram auto-exposure exists.
/// </summary>
public static class ManualExposure
{
    /// <summary>Multiplier the output pass applies to pre-exposed scene radiance.</summary>
    public static float Compute(float sunElevationRadians, float preExposure, float compensation)
    {
        var groundLuminance = Photometry.LambertianLuminance(
            DaylightModel.HorizontalIlluminance(sunElevationRadians),
            cosIncidence: 1.0f,
            albedo: Photometry.MiddleGrayReflectance);

        return PhysicalCamera.ExposureFromAverageLuminance(groundLuminance) * compensation / preExposure;
    }
}
