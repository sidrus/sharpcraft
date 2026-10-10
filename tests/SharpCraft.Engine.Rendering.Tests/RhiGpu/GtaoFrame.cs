using System.Numerics;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The prepass targets and the ambient occlusion of one <see cref="GtaoScene"/> frame, as row-major texels.
/// </summary>
/// <param name="Depth">The prepass depth in the red channel.</param>
/// <param name="Occlusion">The ambient occlusion in the red channel.</param>
/// <param name="NormalRoughness">The prepass world-space normal in RGB and perceptual roughness in alpha.</param>
/// <param name="Velocity">The prepass velocity in red and green.</param>
public sealed record GtaoFrame(Vector4[] Depth, Vector4[] Occlusion, Vector4[] NormalRoughness, Vector4[] Velocity);
