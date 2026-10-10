using System.Numerics;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;

namespace SharpCraft.Engine.Rendering.IBL;

/// <summary>
/// The sun and sky values an image-based lighting bake captures the sky with.
/// </summary>
/// <param name="ToSun">The normalized direction toward the sun.</param>
/// <param name="SunColor">The sun's color.</param>
/// <param name="MieG">The Mie scattering asymmetry.</param>
/// <param name="SunIlluminance">The pre-exposed extraterrestrial illuminance, or 0 without a sun.</param>
/// <param name="NightSkyLuminance">The pre-exposed luminance of the moonless night sky.</param>
/// <param name="PreExposure">The pre-exposure the sky values are scaled by.</param>
public readonly record struct IblBakeInputs(Vector3 ToSun, Vector3 SunColor, float MieG, float SunIlluminance, float NightSkyLuminance, float PreExposure)
{
    private static readonly Vector3 _fallbackLightDirection = Vector3.Normalize(new Vector3(0.8f, -0.5f, 0.1f));
    private static readonly Vector3 _fallbackSunColor = new(1.0f, 0.95f, 0.8f);

    /// <summary>
    /// Returns the bake inputs for a frame.
    /// </summary>
    /// <param name="context">The frame's render context.</param>
    /// <returns>The inputs, with a fixed fallback sun and no sun illuminance when the frame has no sun.</returns>
    public static IblBakeInputs FromContext(RenderContext context)
    {
        var lighting = context.Lighting;
        var sun = lighting.Sun;
        var lightDirection = sun?.Direction ?? _fallbackLightDirection;
        var sunIlluminance = sun is null ? 0.0f : DaylightModel.ExtraterrestrialIlluminanceLux * lighting.PreExposure;

        return new IblBakeInputs(
            Vector3.Normalize(-lightDirection),
            sun?.Color ?? _fallbackSunColor,
            context.Atmosphere.MieG,
            sunIlluminance,
            Photometry.NightSkyLuminance * lighting.PreExposure,
            lighting.PreExposure);
    }
}
