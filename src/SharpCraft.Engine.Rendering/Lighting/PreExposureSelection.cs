namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>Chooses the exposure that shading applies to a frame's lights.</summary>
public static class PreExposureSelection
{
    /// <summary>
    /// Returns the adapted exposure of the latest completed frame when it is positive and finite, and
    /// <see cref="DaylightModel.PreExposure"/> at the sun's elevation otherwise.
    /// </summary>
    public static float Choose(float? adaptedExposure, float sunElevationRadians)
    {
        if (adaptedExposure is { } exposure && float.IsFinite(exposure) && exposure > 0.0f)
        {
            return exposure;
        }

        return DaylightModel.PreExposure(sunElevationRadians);
    }
}
