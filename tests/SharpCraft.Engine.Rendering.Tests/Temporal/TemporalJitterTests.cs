using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Temporal;

namespace SharpCraft.Engine.Rendering.Tests.Temporal;

public class TemporalJitterTests
{
    private const int CycleLength = 8;
    private const float NdcTolerance = 1e-6f;

    private readonly Faker _faker = new();

    [Fact]
    public void CalculateOffset_AtFrameZero_ShouldOffsetOnlyVerticallyByAThirdOfAPixel()
    {
        var width = _faker.Random.Int(1, 3840);
        var height = _faker.Random.Int(1, 2160);

        var offset = TemporalJitter.CalculateOffset(0, width, height);

        var expectedY = -1.0f / (3.0f * height);
        offset.X.Should().Be(0.0f);
        offset.Y.Should().BeApproximately(expectedY, -expectedY * 1e-6f);
    }

    [Fact]
    public void CalculateOffset_AFullCycleLater_ShouldRepeatTheOffset()
    {
        var frameIndex = _faker.Random.Int(0, 100000);
        var width = _faker.Random.Int(1, 3840);
        var height = _faker.Random.Int(1, 2160);

        var later = TemporalJitter.CalculateOffset(frameIndex + CycleLength, width, height);

        later.Should().Be(TemporalJitter.CalculateOffset(frameIndex, width, height));
    }

    [Fact]
    public void CalculateOffset_OverOneCycle_ShouldGiveDistinctOffsetsWithinHalfAPixelOfTheCenter()
    {
        var width = _faker.Random.Int(1, 3840);
        var height = _faker.Random.Int(1, 2160);
        var pixelScale = new Vector2(width / 2.0f, height / 2.0f);

        var pixelOffsets = Enumerable.Range(0, CycleLength)
            .Select(frameIndex => TemporalJitter.CalculateOffset(frameIndex, width, height) * pixelScale)
            .ToList();

        pixelOffsets.Distinct().Should().HaveCount(CycleLength);
        pixelOffsets.Max(offset => MathF.Max(MathF.Abs(offset.X), MathF.Abs(offset.Y))).Should().BeLessThan(0.5f);
    }

    [Fact]
    public void Apply_ForAViewSpacePointInTheFrustum_ShouldMoveItsNdcByTheOffset()
    {
        var aspect = _faker.Random.Float(0.5f, 2.5f);
        var projection = ReversedZ.InfinitePerspective(float.DegreesToRadians(_faker.Random.Float(40.0f, 100.0f)), aspect, _faker.Random.Float(0.05f, 0.5f));
        var offset = TemporalJitter.CalculateOffset(_faker.Random.Int(0, 100000), _faker.Random.Int(1, 3840), _faker.Random.Int(1, 2160));
        var viewZ = -_faker.Random.Float(0.5f, 500.0f);
        var point = new Vector3(
            _faker.Random.Float(-1.0f, 1.0f) * -viewZ / projection.M11,
            _faker.Random.Float(-1.0f, 1.0f) * -viewZ / projection.M22,
            viewZ);

        var jittered = ProjectToNdc(point, TemporalJitter.Apply(projection, offset));

        var expected = ProjectToNdc(point, projection) + offset;
        jittered.X.Should().BeApproximately(expected.X, NdcTolerance);
        jittered.Y.Should().BeApproximately(expected.Y, NdcTolerance);
    }

    private static Vector2 ProjectToNdc(Vector3 point, Matrix4x4 projection)
    {
        var clip = Vector4.Transform(new Vector4(point, 1.0f), projection);
        return new Vector2(clip.X, clip.Y) / clip.W;
    }
}
