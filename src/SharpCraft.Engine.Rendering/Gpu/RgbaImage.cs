namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// A tightly packed RGBA8 image on the CPU.
/// </summary>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
/// <param name="Pixels">The pixels, four bytes each, rows top to bottom with no padding.</param>
public sealed record RgbaImage(int Width, int Height, byte[] Pixels);
