namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The fog settings of one volumetric pass test frame.
/// </summary>
/// <param name="Density">The scattering and extinction coefficient at the fog floor.</param>
/// <param name="Extinction">The extra haze extinction.</param>
/// <param name="Intensity">The in-scatter scale and extinction fade.</param>
/// <param name="Samples">The march step count.</param>
/// <param name="FrameIndex">The frame number that animates the dither.</param>
public sealed record VolumetricFog(float Density, float Extinction, float Intensity, int Samples, int FrameIndex);
