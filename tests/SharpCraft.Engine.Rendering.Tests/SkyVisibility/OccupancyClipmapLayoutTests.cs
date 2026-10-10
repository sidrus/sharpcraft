using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.SkyVisibility;

namespace SharpCraft.Engine.Rendering.Tests.SkyVisibility;

public sealed class OccupancyClipmapLayoutTests
{
    private const int SnapCells = 8;

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(0, -5000.0f, 0.0f)]
    [InlineData(1, -5000.0f, 0.0f)]
    [InlineData(2, -5000.0f, 0.0f)]
    [InlineData(0, 0.0f, 5000.0f)]
    [InlineData(1, 0.0f, 5000.0f)]
    [InlineData(2, 0.0f, 5000.0f)]
    public void CalculateOrigin_WhenCameraMovesHorizontally_ShouldPlaceTheCameraCellThirtyTwoToThirtyNineCellsPastASnappedOrigin(int level, float min, float max)
    {
        var camera = new Vector3(_faker.Random.Float(min, max), _faker.Random.Float(0.0f, 255.0f), _faker.Random.Float(min, max));
        var cellSize = 1 << level;

        var origin = OccupancyClipmapLayout.CalculateOrigin(level, camera);

        var cameraCells = new[] { camera.X, camera.Z }.Select(coordinate => (int)MathF.Floor(coordinate / cellSize));
        var originCells = new[] { origin.X, origin.Z }.Select(coordinate => coordinate / cellSize).ToList();
        originCells.Select(cell => ((cell % SnapCells) + SnapCells) % SnapCells).Should().Equal(0, 0);
        cameraCells.Zip(originCells, (cameraCell, originCell) => cameraCell - originCell).Should().AllSatisfy(offset => offset.Should().BeInRange(32, 39));
    }

    [Theory]
    [InlineData(0, 0.0f, 20.0f, 0)]
    [InlineData(1, 0.0f, 20.0f, 0)]
    [InlineData(2, 0.0f, 20.0f, 0)]
    [InlineData(0, 240.0f, 255.9f, 192)]
    [InlineData(1, 240.0f, 255.9f, 128)]
    [InlineData(2, 240.0f, 255.9f, 0)]
    public void CalculateOrigin_WhenCameraIsNearTheWorldFloorOrCeiling_ShouldClampTheVerticalOrigin(int level, float min, float max, int expected)
    {
        var camera = new Vector3(_faker.Random.Float(-5000.0f, 5000.0f), _faker.Random.Float(min, max), _faker.Random.Float(-5000.0f, 5000.0f));

        var origin = OccupancyClipmapLayout.CalculateOrigin(level, camera);

        origin.Y.Should().Be(expected);
    }
}
