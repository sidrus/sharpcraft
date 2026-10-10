namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// The windowed inverse-square falloff of a punctual light, which reaches zero at the light's range.
/// </summary>
public static class PointLightFalloff
{
    private const float MinDistance = 0.01f;

    /// <summary>
    /// The falloff at <paramref name="distance"/> meters from a light whose falloff ends at <paramref name="range"/> meters, in 1/m².
    /// </summary>
    public static float Calculate(float distance, float range)
    {
        var ratio = distance / range;
        var window = Math.Clamp(1.0f - (ratio * ratio * ratio * ratio), 0.0f, 1.0f);
        return window * window / MathF.Max(distance * distance, MinDistance * MinDistance);
    }
}
