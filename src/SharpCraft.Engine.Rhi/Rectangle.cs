namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A pixel rectangle with a top-left origin.
/// </summary>
/// <param name="X">The left edge in pixels.</param>
/// <param name="Y">The top edge in pixels.</param>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
public readonly record struct Rectangle(int X, int Y, int Width, int Height);
