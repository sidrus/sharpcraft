namespace SharpCraft.Engine.Rendering.Exposure;

/// <summary>
/// The adaptation clock of the histogram auto-exposure.
/// </summary>
public static class ExposureAdaptation
{
    private const float MaxDeltaSeconds = 0.25f;

    /// <summary>
    /// Returns the fraction of the way the adapted exposure moves toward its target in one frame.
    /// </summary>
    /// <param name="deltaSeconds">The frame time in seconds, clamped to [0, 0.25].</param>
    /// <param name="adaptationRate">The adaptation speed per second.</param>
    public static float CalculateTimeCoefficient(float deltaSeconds, float adaptationRate) =>
        1f - MathF.Exp(-Math.Clamp(deltaSeconds, 0f, MaxDeltaSeconds) * adaptationRate);
}
