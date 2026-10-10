namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The adapted exposure after one frame of histogram auto-exposure.
/// </summary>
/// <param name="StoredExposure">The exposure copied out of the exposure buffer.</param>
/// <param name="LoadedExposure">The exposure <c>LoadExposure</c> read through the buffer's raw view.</param>
/// <param name="CompletedExposure">What <c>ReadCompletedExposure</c> returned before the frame's <c>AddPasses</c>.</param>
public readonly record struct ExposureReading(float StoredExposure, float LoadedExposure, float? CompletedExposure);
