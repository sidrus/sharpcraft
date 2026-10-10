using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Exposure;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Exposure;

public class LocalExposurePyramidTests
{
    private const int RegionLodOffset = 6;

    private readonly Faker _faker = new();

    [Fact]
    public void CalculateLevelSizes_ForAnEvenSize_ShouldMatchTheMipChainOfTheHalfResolutionBase()
    {
        var width = _faker.Random.Int(1, 2048) * 2;
        var height = _faker.Random.Int(1, 2048) * 2;

        var sizes = LocalExposurePyramid.CalculateLevelSizes(width, height);

        sizes.Should().Equal(CreateMipChain(width / 2, height / 2));
    }

    [Fact]
    public void CalculateLevelSizes_ForAnOddSize_ShouldFloorTheHalfResolutionBase()
    {
        var width = (_faker.Random.Int(1, 2048) * 2) + 1;
        var height = (_faker.Random.Int(1, 2048) * 2) + 1;

        var sizes = LocalExposurePyramid.CalculateLevelSizes(width, height);

        sizes.Should().Equal(CreateMipChain((width - 1) / 2, (height - 1) / 2));
    }

    [Fact]
    public void CalculateLevelSizes_WhenTheAxesReachOneAtDifferentLevels_ShouldKeepTheShorterAxisAtOne()
    {
        var sizes = LocalExposurePyramid.CalculateLevelSizes(64, 8);

        sizes.Should().Equal(
            new Extent2D(32, 4),
            new Extent2D(16, 2),
            new Extent2D(8, 1),
            new Extent2D(4, 1),
            new Extent2D(2, 1),
            new Extent2D(1, 1));
    }

    [Fact]
    public void CalculateLevelSizes_WhenAnAxisIsOnePixel_ShouldKeepThatAxisAtOne()
    {
        var height = _faker.Random.Int(2, 4096);

        var sizes = LocalExposurePyramid.CalculateLevelSizes(1, height);

        sizes.Should().Equal(CreateMipChain(1, height / 2));
    }

    [Fact]
    public void FindRegionLevel_WhenTheChainIsLongerThanTheOffset_ShouldPickTheLevelSixAboveTheLast()
    {
        var levelCount = _faker.Random.Int(RegionLodOffset + 1, 16);

        var level = LocalExposurePyramid.FindRegionLevel(levelCount);

        level.Should().Be(levelCount - 1 - RegionLodOffset);
    }

    [Fact]
    public void FindRegionLevel_WhenTheChainIsNoLongerThanTheOffset_ShouldPickTheFirstLevel()
    {
        var levelCount = _faker.Random.Int(1, RegionLodOffset + 1);

        var level = LocalExposurePyramid.FindRegionLevel(levelCount);

        level.Should().Be(0);
    }

    private static List<Extent2D> CreateMipChain(int baseWidth, int baseHeight)
    {
        var count = (int)Math.Floor(Math.Log2(Math.Max(baseWidth, baseHeight))) + 1;
        return [.. Enumerable.Range(0, count).Select(level => new Extent2D(Math.Max(1, baseWidth >> level), Math.Max(1, baseHeight >> level)))];
    }
}
