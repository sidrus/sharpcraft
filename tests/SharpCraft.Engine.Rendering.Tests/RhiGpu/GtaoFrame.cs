using System.Numerics;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The prepass depth and the ambient occlusion of one <see cref="GtaoScene"/> frame, each in the red channel of row-major texels.
/// </summary>
/// <param name="Depth">The prepass depth.</param>
/// <param name="Occlusion">The ambient occlusion.</param>
public sealed record GtaoFrame(Vector4[] Depth, Vector4[] Occlusion);
