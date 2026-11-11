using SharpCraft.Engine.Rendering.Graph;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the contact shadow pass reads.
/// </summary>
/// <param name="Depth">The scene depth the rays are marched over.</param>
/// <param name="FrameIndex">The frame counter that shifts the start dither over eight frames.</param>
public sealed record ContactShadowDraw(TextureRef Depth, int FrameIndex);
