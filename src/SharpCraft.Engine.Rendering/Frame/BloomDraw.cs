using SharpCraft.Engine.Rendering.Graph;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The inputs of the bloom passes.
/// </summary>
/// <param name="Source">The HDR scene color the pyramid downsamples.</param>
/// <param name="Width">The source width in pixels.</param>
/// <param name="Height">The source height in pixels.</param>
/// <param name="Threshold">The soft-knee threshold of the first downsample's prefilter.</param>
/// <param name="MaxLuminance">The largest value per channel the prefilter lets through.</param>
public sealed record BloomDraw(TextureRef Source, int Width, int Height, float Threshold, float MaxLuminance);
