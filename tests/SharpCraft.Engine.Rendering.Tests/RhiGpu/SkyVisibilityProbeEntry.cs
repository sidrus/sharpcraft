namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The compute entries of <c>SkyVisibilityProbe.hlsl</c>.
/// </summary>
public enum SkyVisibilityProbeEntry
{
    /// <summary>
    /// <c>TraceOccupancy</c>, stored in x.
    /// </summary>
    Trace,

    /// <summary>
    /// <c>EvaluateSkyVisibility</c>, stored in every component.
    /// </summary>
    Visibility
}
