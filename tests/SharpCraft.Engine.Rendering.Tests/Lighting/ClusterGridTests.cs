using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Lighting;

public class ClusterGridTests
{
    private const int TilesPerSlice = ClusterGrid.TilesX * ClusterGrid.TilesY;
    private const int PointCount = 500;
    private const float BoundsTolerance = 1e-3f;

    private readonly Faker _faker = new();

    public static TheoryData<int> SliceBoundaries { get; } = [.. Enumerable.Range(1, ClusterGrid.Slices - 1)];

    [Fact]
    public void SliceOf_AtOrInsideTheNearPlane_ShouldReturnTheFirstSlice()
    {
        var depth = _faker.Random.Float(0f, ClusterGrid.NearDepth);

        var slice = ClusterGrid.SliceOf(-depth);

        slice.Should().Be(0);
    }

    [Fact]
    public void SliceOf_AtTheFarPlane_ShouldReturnTheLastSlice()
    {
        var slice = ClusterGrid.SliceOf(-ClusterGrid.FarDepth);

        slice.Should().Be(ClusterGrid.Slices - 1);
    }

    [Fact]
    public void SliceOf_BeyondTheFarPlane_ShouldClampToTheLastSlice()
    {
        var depth = _faker.Random.Float(ClusterGrid.FarDepth, 100_000f);

        var slice = ClusterGrid.SliceOf(-depth);

        slice.Should().Be(ClusterGrid.Slices - 1);
    }

    [Fact]
    public void SliceOf_BehindTheCamera_ShouldReturnTheFirstSlice()
    {
        var viewZ = _faker.Random.Float(0f, 1000f);

        var slice = ClusterGrid.SliceOf(viewZ);

        slice.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(SliceBoundaries))]
    public void SliceOf_AroundAnExponentialBoundary_ShouldSplitAtTheBoundary(int boundary)
    {
        var depth = BoundaryDepth(boundary);

        int[] slices = [ClusterGrid.SliceOf(-depth * 0.999f), ClusterGrid.SliceOf(-depth * 1.001f)];

        slices.Should().Equal(boundary - 1, boundary);
    }

    [Fact]
    public void IndexOf_AtTheTopLeftPixel_ShouldReturnTheFirstTileOfTheSlice()
    {
        var slice = _faker.Random.Int(0, ClusterGrid.Slices - 1);

        var index = ClusterGrid.IndexOf(Vector2.Zero, -MidSliceDepth(slice), CreateScreenSize());

        index.Should().Be(slice * TilesPerSlice);
    }

    [Fact]
    public void IndexOf_AtTheBottomRightPixel_ShouldReturnTheLastTileOfTheSlice()
    {
        var slice = _faker.Random.Int(0, ClusterGrid.Slices - 1);
        var screen = CreateScreenSize();

        var index = ClusterGrid.IndexOf(new Vector2(screen.Width - 1, screen.Height - 1), -MidSliceDepth(slice), screen);

        index.Should().Be((slice * TilesPerSlice) + TilesPerSlice - 1);
    }

    [Fact]
    public void IndexOf_InsideATile_ShouldReturnThatTilesCluster()
    {
        var screen = CreateScreenSize();
        var tileX = _faker.Random.Int(0, ClusterGrid.TilesX - 1);
        var tileY = _faker.Random.Int(0, ClusterGrid.TilesY - 1);
        var slice = _faker.Random.Int(0, ClusterGrid.Slices - 1);
        var pixel = new Vector2(
            (tileX + _faker.Random.Float(0.05f, 0.95f)) * screen.Width / ClusterGrid.TilesX,
            (tileY + _faker.Random.Float(0.05f, 0.95f)) * screen.Height / ClusterGrid.TilesY);

        var index = ClusterGrid.IndexOf(pixel, -MidSliceDepth(slice), screen);

        index.Should().Be(tileX + (tileY * ClusterGrid.TilesX) + (slice * TilesPerSlice));
    }

    [Fact]
    public void BoundsOf_ForTheClusterOfAProjectedViewSpacePoint_ShouldContainThePoint()
    {
        var screen = CreateScreenSize();
        var projection = ReversedZ.InfinitePerspective(
            float.DegreesToRadians(_faker.Random.Float(30f, 110f)),
            screen.Width / (float)screen.Height,
            ClusterGrid.NearDepth);
        var tanHalfFov = new Vector2(1f / projection.M11, 1f / projection.M22);

        for (var point = 0; point < PointCount; point++)
        {
            var depth = _faker.Random.Float(ClusterGrid.NearDepth, ClusterGrid.FarDepth);
            var position = new Vector3(
                _faker.Random.Float(-1f, 1f) * tanHalfFov.X * depth,
                _faker.Random.Float(-1f, 1f) * tanHalfFov.Y * depth,
                -depth);

            var bounds = ClusterGrid.BoundsOf(ClusterGrid.IndexOf(ProjectToPixel(position, projection, screen), position.Z, screen), tanHalfFov);

            var tolerance = BoundsTolerance * depth;
            position.X.Should().BeInRange(bounds.Min.X - tolerance, bounds.Max.X + tolerance);
            position.Y.Should().BeInRange(bounds.Min.Y - tolerance, bounds.Max.Y + tolerance);
            position.Z.Should().BeInRange(bounds.Min.Z - tolerance, bounds.Max.Z + tolerance);
        }
    }

    [Fact]
    public void BoundsOf_ForTheTopLeftTile_ShouldLieAboveAndLeftOfTheViewAxis()
    {
        var tanHalfFov = new Vector2(_faker.Random.Float(0.2f, 2f), _faker.Random.Float(0.2f, 2f));
        var slice = _faker.Random.Int(0, ClusterGrid.Slices - 1);

        var bounds = ClusterGrid.BoundsOf(slice * TilesPerSlice, tanHalfFov);

        (bounds.Min.X / bounds.Min.Z).Should().BeApproximately(tanHalfFov.X, 1e-5f);
        (bounds.Max.Y / -bounds.Min.Z).Should().BeApproximately(tanHalfFov.Y, 1e-5f);
    }

    [Fact]
    public void BoundsOf_ForTheNextSlice_ShouldStartWhereTheClusterEnds()
    {
        var tanHalfFov = new Vector2(_faker.Random.Float(0.2f, 2f), _faker.Random.Float(0.2f, 2f));
        var index = _faker.Random.Int(0, ClusterGrid.ClusterCount - TilesPerSlice - 1);

        var bounds = ClusterGrid.BoundsOf(index, tanHalfFov);
        var next = ClusterGrid.BoundsOf(index + TilesPerSlice, tanHalfFov);

        next.Max.Z.Should().BeApproximately(bounds.Min.Z, MathF.Abs(bounds.Min.Z) * 1e-5f);
        next.Min.Z.Should().BeLessThan(bounds.Min.Z);
    }

    private static float BoundaryDepth(float slice) =>
        ClusterGrid.NearDepth * MathF.Pow(ClusterGrid.FarDepth / ClusterGrid.NearDepth, slice / ClusterGrid.Slices);

    private static float MidSliceDepth(int slice) => BoundaryDepth(slice + 0.5f);

    private static Vector2 ProjectToPixel(Vector3 position, Matrix4x4 projection, Extent2D screen)
    {
        var clip = Vector4.Transform(new Vector4(position, 1f), projection);
        var ndc = new Vector2(clip.X, clip.Y) / clip.W;
        return new Vector2((ndc.X + 1f) * 0.5f * screen.Width, (1f - ndc.Y) * 0.5f * screen.Height);
    }

    private Extent2D CreateScreenSize() => new(_faker.Random.Int(64, 4096), _faker.Random.Int(64, 4096));
}
