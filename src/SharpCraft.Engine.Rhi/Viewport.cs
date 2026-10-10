namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The viewport transform with a top-left origin and Direct3D depth range.
/// </summary>
/// <param name="X">The left edge in pixels.</param>
/// <param name="Y">The top edge in pixels.</param>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
/// <param name="MinDepth">The depth that NDC depth 0 maps to.</param>
/// <param name="MaxDepth">The depth that NDC depth 1 maps to.</param>
public readonly record struct Viewport(float X, float Y, float Width, float Height, float MinDepth, float MaxDepth);
