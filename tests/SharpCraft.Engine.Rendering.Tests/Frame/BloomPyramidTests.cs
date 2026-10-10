using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Frame;

public class BloomPyramidTests
{
    private const int MaxLevels = 6;
    private const int MinLevelSize = 4;

    private readonly Faker _faker = new();

    [Fact]
    public void CalculateLevelSizes_WhenTheSourceHoldsEveryLevel_ShouldHalveBothAxesForSixLevels()
    {
        var width = _faker.Random.Int(MinLevelSize << MaxLevels, 8192);
        var height = _faker.Random.Int(MinLevelSize << MaxLevels, 8192);

        var levels = BloomPyramid.CalculateLevelSizes(width, height);

        levels.Should().Equal(Enumerable.Range(1, MaxLevels).Select(level => new Extent2D(width >> level, height >> level)));
    }

    [Fact]
    public void CalculateLevelSizes_WhenTheWidthRunsOutFirst_ShouldStopBeforeTheFirstLevelNarrowerThanFour()
    {
        var expectedCount = _faker.Random.Int(1, MaxLevels - 1);
        var width = _faker.Random.Int(MinLevelSize << expectedCount, (MinLevelSize << (expectedCount + 1)) - 1);
        var height = _faker.Random.Int(MinLevelSize << MaxLevels, 8192);

        var levels = BloomPyramid.CalculateLevelSizes(width, height);

        levels.Should().Equal(Enumerable.Range(1, expectedCount).Select(level => new Extent2D(width >> level, height >> level)));
    }

    [Fact]
    public void CalculateLevelSizes_WhenTheHeightRunsOutFirst_ShouldStopBeforeTheFirstLevelShorterThanFour()
    {
        var expectedCount = _faker.Random.Int(1, MaxLevels - 1);
        var width = _faker.Random.Int(MinLevelSize << MaxLevels, 8192);
        var height = _faker.Random.Int(MinLevelSize << expectedCount, (MinLevelSize << (expectedCount + 1)) - 1);

        var levels = BloomPyramid.CalculateLevelSizes(width, height);

        levels.Should().Equal(Enumerable.Range(1, expectedCount).Select(level => new Extent2D(width >> level, height >> level)));
    }

    [Fact]
    public void CalculateLevelSizes_WhenTheSourceIsTooSmallForAnyLevel_ShouldReturnNoLevel()
    {
        var width = _faker.Random.Int(1, (MinLevelSize * 2) - 1);
        var height = _faker.Random.Int(1, 8192);

        var levels = BloomPyramid.CalculateLevelSizes(width, height);

        levels.Should().BeEmpty();
    }

    [Fact]
    public void CalculateUpsampleWeight_ForTheFirstUpsample_ShouldWeighTheSmallerLevelAsMuchAsTheDestination()
    {
        var levelCount = _faker.Random.Int(2, MaxLevels);

        var weight = BloomPyramid.CalculateUpsampleWeight(levelCount, levelCount - 2);

        weight.Should().Be(0.5f);
    }

    [Fact]
    public void CalculateUpsampleWeight_AcrossTheWholeChain_ShouldWeighEveryLevelEqually()
    {
        var levelCount = _faker.Random.Int(2, MaxLevels);
        var contributions = new float[levelCount];
        contributions[levelCount - 1] = 1.0f;

        for (var destination = levelCount - 2; destination >= 0; destination--)
        {
            var weight = BloomPyramid.CalculateUpsampleWeight(levelCount, destination);
            for (var level = destination + 1; level < levelCount; level++)
            {
                contributions[level] *= weight;
            }

            contributions[destination] = 1.0f - weight;
        }

        contributions.Should().AllSatisfy(contribution => contribution.Should().BeApproximately(1.0f / levelCount, 1e-6f));
    }
}
