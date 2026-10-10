using System.Numerics;

namespace SharpCraft.Engine.Rendering.Temporal;

/// <summary>
/// The sub-pixel projection jitter that temporal antialiasing integrates over frames.
/// </summary>
public static class TemporalJitter
{
    private const int CycleLength = 8;

    /// <summary>
    /// Returns the frame's jitter in NDC units, sample <c>frameIndex % 8 + 1</c> of the Halton (2, 3) sequence centered on the pixel.
    /// </summary>
    /// <param name="frameIndex">The frame's index, which repeats the sequence every 8 frames.</param>
    /// <param name="width">The render width in pixels.</param>
    /// <param name="height">The render height in pixels.</param>
    public static Vector2 CalculateOffset(int frameIndex, int width, int height)
    {
        var sample = (frameIndex % CycleLength) + 1;
        return new Vector2(
            (CalculateHalton(sample, 2) - 0.5f) * 2.0f / width,
            (CalculateHalton(sample, 3) - 0.5f) * 2.0f / height);
    }

    /// <summary>
    /// Returns the reversed-Z infinite projection with clip x and y shifted by the offset times w, which moves every NDC position by the offset.
    /// </summary>
    /// <param name="projection">A projection whose clip w is the negated view-space z.</param>
    /// <param name="offset">The NDC offset from <see cref="CalculateOffset"/>.</param>
    public static Matrix4x4 Apply(Matrix4x4 projection, Vector2 offset)
    {
        projection.M31 -= offset.X;
        projection.M32 -= offset.Y;
        return projection;
    }

    private static float CalculateHalton(int index, int radix)
    {
        var result = 0.0f;
        var fraction = 1.0f;
        while (index > 0)
        {
            fraction /= radix;
            result += fraction * (index % radix);
            index /= radix;
        }

        return result;
    }
}
