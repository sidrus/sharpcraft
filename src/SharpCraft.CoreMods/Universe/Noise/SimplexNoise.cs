using SharpCraft.Sdk.Numerics;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.CoreMods.Universe.Noise;

/// <summary>
/// Implements a 2D Simplex Noise generator.
/// </summary>
public sealed class SimplexNoise : INoiseGenerator
{
    private readonly int[] _perm;

    /// <summary>
    /// Initializes a new instance of the <see cref="SimplexNoise"/> class with a given seed.
    /// </summary>
    /// <param name="seed">The seed for random generation.</param>
    public SimplexNoise(int seed = 12345)
    {
        var random = new Random(seed);
        _perm = new int[512];
        var p = Enumerable.Range(0, 256)
            .OrderBy(x => random.Next())
            .ToArray();

        for (var i = 0; i < 512; i++)
        {
            _perm[i] = p[i & 255];
        }
    }

    /// <inheritdoc />
    public float Evaluate(float x, float y)
    {
        const float f2 = 0.366025403f; // (Math.Sqrt(3) - 1) / 2
        const float g2 = 0.211324865f; // (3 - Math.Sqrt(3)) / 6

        var s = (x + y) * f2;
        var i = (int)MathF.Floor(x + s);
        var j = (int)MathF.Floor(y + s);

        var t = (i + j) * g2;
        var X0 = i - t;
        var Y0 = j - t;
        var x0 = x - X0;
        var y0 = y - Y0;

        int i1, j1;
        if (x0 > y0)
        {
            i1 = 1;
            j1 = 0;
        }
        else
        {
            i1 = 0;
            j1 = 1;
        }

        var x1 = x0 - i1 + g2;
        var y1 = y0 - j1 + g2;
        var x2 = x0 - 1f + 2f * g2;
        var y2 = y0 - 1f + 2f * g2;

        var ii = i & 255;
        var jj = j & 255;
        var gi0 = _perm[ii + _perm[jj]] % 12;
        var gi1 = _perm[ii + i1 + _perm[jj + j1]] % 12;
        var gi2 = _perm[ii + 1 + _perm[jj + 1]] % 12;

        var t0 = 0.5f - x0 * x0 - y0 * y0;
        var n0 = t0 < 0 ? 0 : t0 * t0 * t0 * t0 * MathUtils.Dot(gi0, x0, y0);

        var t1 = 0.5f - x1 * x1 - y1 * y1;
        var n1 = t1 < 0 ? 0 : t1 * t1 * t1 * t1 * MathUtils.Dot(gi1, x1, y1);

        var t2 = 0.5f - x2 * x2 - y2 * y2;
        var n2 = t2 < 0 ? 0 : t2 * t2 * t2 * t2 * MathUtils.Dot(gi2, x2, y2);

        return 70f * (n0 + n1 + n2);
    }
}