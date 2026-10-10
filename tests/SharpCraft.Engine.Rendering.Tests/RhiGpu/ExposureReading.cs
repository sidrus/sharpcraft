namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The adapted gain after one frame of histogram auto-exposure.
/// </summary>
/// <param name="StoredGain">The gain copied out of the exposure buffer.</param>
/// <param name="LoadedGain">The gain <c>LoadExposure</c> read through the buffer's raw view.</param>
public readonly record struct ExposureReading(float StoredGain, float LoadedGain);
