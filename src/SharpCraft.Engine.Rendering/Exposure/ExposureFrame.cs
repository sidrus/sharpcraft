using SharpCraft.Engine.Rendering.Graph;

namespace SharpCraft.Engine.Rendering.Exposure;

/// <summary>
/// One frame's inputs to the histogram auto-exposure.
/// </summary>
/// <param name="SceneColor">The pre-exposed HDR scene color the histogram meters.</param>
/// <param name="Width">The scene color's width in texels.</param>
/// <param name="Height">The scene color's height in texels.</param>
/// <param name="MinEv100">The brightest exposure permitted, as EV100.</param>
/// <param name="MaxEv100">The darkest exposure permitted, as EV100.</param>
/// <param name="InversePreExposure">The reciprocal of the shading-time pre-exposure.</param>
/// <param name="TimeCoefficient">The fraction of the way the exposure moves toward its target, from <see cref="ExposureAdaptation.CalculateTimeCoefficient"/>.</param>
public sealed record ExposureFrame(
    TextureRef SceneColor,
    int Width,
    int Height,
    float MinEv100,
    float MaxEv100,
    float InversePreExposure,
    float TimeCoefficient);
