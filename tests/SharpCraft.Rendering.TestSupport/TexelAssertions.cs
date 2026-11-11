using System.Numerics;
using AwesomeAssertions;

namespace SharpCraft.Rendering.TestSupport;

/// <summary>
/// Compares read-back texels within a tolerance, because hardware and software devices differ in the last bits.
/// </summary>
public static class TexelAssertions
{
    /// <summary>
    /// Asserts that every channel of every texel is within <paramref name="tolerance"/> of the expected texel at the same position.
    /// </summary>
    /// <param name="actual">The read-back texels.</param>
    /// <param name="expected">The expected texels.</param>
    /// <param name="tolerance">The largest allowed difference per channel.</param>
    public static void ShouldBeApproximately(this IReadOnlyList<Vector4> actual, IReadOnlyList<Vector4> expected, float tolerance) =>
        actual.Should().BeEquivalentTo(
            expected,
            options => options
                .ComparingByMembers<Vector4>()
                .WithStrictOrdering()
                .Using<float>(context => context.Subject.Should().BeApproximately(context.Expectation, tolerance))
                .WhenTypeIs<float>());

    /// <summary>
    /// Asserts that every channel of every texel is within <paramref name="relativeTolerance"/> times the expected channel's magnitude of it.
    /// </summary>
    /// <param name="actual">The read-back texels.</param>
    /// <param name="expected">The expected texels.</param>
    /// <param name="relativeTolerance">The largest allowed difference per channel as a fraction of the expected value.</param>
    public static void ShouldBeApproximatelyRelative(this IReadOnlyList<Vector4> actual, IReadOnlyList<Vector4> expected, float relativeTolerance) =>
        actual.Should().BeEquivalentTo(
            expected,
            options => options
                .ComparingByMembers<Vector4>()
                .WithStrictOrdering()
                .Using<float>(context => context.Subject.Should().BeApproximately(context.Expectation, MathF.Abs(context.Expectation) * relativeTolerance))
                .WhenTypeIs<float>());
}
