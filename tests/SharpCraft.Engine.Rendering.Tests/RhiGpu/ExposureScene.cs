namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// A pre-exposed scene whose top half and bottom half each hold one gray luminance.
/// </summary>
/// <param name="TopLuminance">The pre-exposed luminance of the top half.</param>
/// <param name="BottomLuminance">The pre-exposed luminance of the bottom half.</param>
/// <param name="PreExposure">The pre-exposure the scene was shaded with.</param>
public sealed record ExposureScene(float TopLuminance, float BottomLuminance, float PreExposure);
