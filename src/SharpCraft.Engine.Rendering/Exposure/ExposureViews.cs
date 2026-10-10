using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Exposure;

/// <summary>
/// The adapted exposure a later pass reads.
/// </summary>
/// <param name="Buffer">The exposure buffer's graph reference, which the reading pass declares with <see cref="PassBuilder.ReadBuffer"/> at pixel shading.</param>
/// <param name="View">The raw view over the buffer, which <c>LoadExposure</c> in <c>Common/Exposure.hlsli</c> reads.</param>
public readonly record struct ExposureViews(BufferRef Buffer, BindlessIndex View);
