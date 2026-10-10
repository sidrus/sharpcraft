using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.ScreenSpace;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.ScreenSpace;

public class HiZPyramidTests
{
    private const int MaxExponent = 13;

    private readonly Faker _faker = new();

    [Fact]
    public void CalculateMipCount_WhenTheWidthIsTheLongerAxis_ShouldReturnTheFlooredLog2OfTheWidthPlusOne()
    {
        var exponent = _faker.Random.Int(0, MaxExponent);
        var width = _faker.Random.Int(1 << exponent, (2 << exponent) - 1);
        var height = _faker.Random.Int(1, width);

        var mipCount = HiZPyramid.CalculateMipCount(new Extent2D(width, height));

        mipCount.Should().Be(exponent + 1);
    }

    [Fact]
    public void CalculateMipCount_WhenTheHeightIsTheLongerAxis_ShouldReturnTheFlooredLog2OfTheHeightPlusOne()
    {
        var exponent = _faker.Random.Int(0, MaxExponent);
        var height = _faker.Random.Int(1 << exponent, (2 << exponent) - 1);
        var width = _faker.Random.Int(1, height);

        var mipCount = HiZPyramid.CalculateMipCount(new Extent2D(width, height));

        mipCount.Should().Be(exponent + 1);
    }
}
