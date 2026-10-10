using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Lighting;

public class PreExposureSelectionTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Choose_WhenAdaptedExposureIsPositive_ShouldReturnItExactly()
    {
        var adaptedExposure = _faker.Random.Float(1e-6f, 10.0f);

        var preExposure = PreExposureSelection.Choose(adaptedExposure, DrawElevation());

        preExposure.Should().Be(adaptedExposure);
    }

    [Fact]
    public void Choose_WhenAdaptedExposureExceedsTheSunDiskCeilingAtAHighSun_ShouldReturnItExactly()
    {
        var elevation = float.DegreesToRadians(_faker.Random.Float(60.0f, 90.0f));
        var diskCeiling = Photometry.HalfPrecisionMaxValue * Photometry.SunSolidAngleSteradians
            / DaylightModel.DirectNormalIlluminance(elevation);
        var adaptedExposure = diskCeiling * _faker.Random.Float(2.0f, 1000.0f);

        var preExposure = PreExposureSelection.Choose(adaptedExposure, elevation);

        preExposure.Should().Be(adaptedExposure);
    }

    [Fact]
    public void Choose_WhenAdaptedExposureIsNull_ShouldFallBackToTheDaylightModel()
    {
        var elevation = DrawElevation();

        var preExposure = PreExposureSelection.Choose(null, elevation);

        preExposure.Should().Be(DaylightModel.PreExposure(elevation));
    }

    [Fact]
    public void Choose_WhenAdaptedExposureIsNegative_ShouldFallBackToTheDaylightModel()
    {
        var elevation = DrawElevation();

        var preExposure = PreExposureSelection.Choose(-_faker.Random.Float(1e-6f, 10.0f), elevation);

        preExposure.Should().Be(DaylightModel.PreExposure(elevation));
    }

    [Theory]
    [InlineData(0.0f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void Choose_WhenAdaptedExposureIsUnusable_ShouldFallBackToTheDaylightModel(float adaptedExposure)
    {
        var elevation = DrawElevation();

        var preExposure = PreExposureSelection.Choose(adaptedExposure, elevation);

        preExposure.Should().Be(DaylightModel.PreExposure(elevation));
    }

    private float DrawElevation() =>
        float.DegreesToRadians(_faker.Random.Float(-90.0f, 90.0f));
}
