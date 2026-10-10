namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// A pre-exposed scene whose top rows hold one gray luminance and whose remaining rows hold another.
/// </summary>
/// <param name="TopLuminance">The pre-exposed luminance of the top rows.</param>
/// <param name="TopRows">How many rows from the top of the <see cref="ExposureMeter.SceneSize"/> square scene hold <paramref name="TopLuminance"/>.</param>
/// <param name="BottomLuminance">The pre-exposed luminance of the remaining rows.</param>
/// <param name="PreExposure">The pre-exposure the scene was shaded with.</param>
public sealed record ExposureScene(float TopLuminance, int TopRows, float BottomLuminance, float PreExposure);
