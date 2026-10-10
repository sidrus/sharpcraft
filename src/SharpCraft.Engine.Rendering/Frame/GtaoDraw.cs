using SharpCraft.Engine.Rendering.Graph;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the GTAO pass reads.
/// </summary>
/// <param name="Depth">The prepass depth the occlusion is reconstructed from.</param>
/// <param name="NormalRoughness">The prepass world-space normal and perceptual roughness, whose normal orients the occlusion.</param>
/// <param name="FrameIndex">The frame counter that rotates the sample pattern over eight frames.</param>
public sealed record GtaoDraw(TextureRef Depth, TextureRef NormalRoughness, int FrameIndex);
