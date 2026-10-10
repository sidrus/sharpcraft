using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Exposure;

namespace SharpCraft.Engine.Rendering.Tests.Exposure;

public class ExposureAdaptationTests
{
    private const float MaxDeltaSeconds = 0.25f;

    private readonly Faker _faker = new();

    [Fact]
    public void CalculateTimeCoefficient_WhenNoTimeHasPassed_ShouldReturnZero()
    {
        var coefficient = ExposureAdaptation.CalculateTimeCoefficient(0f, _faker.Random.Float(0.1f, 10f));

        coefficient.Should().Be(0f);
    }

    [Fact]
    public void CalculateTimeCoefficient_WhenTheDeltaExceedsTheClamp_ShouldMatchTheClampedDelta()
    {
        var rate = _faker.Random.Float(0.1f, 10f);
        var delta = _faker.Random.Float(MaxDeltaSeconds + 0.01f, 100f);

        var coefficient = ExposureAdaptation.CalculateTimeCoefficient(delta, rate);

        coefficient.Should().Be(ExposureAdaptation.CalculateTimeCoefficient(MaxDeltaSeconds, rate));
    }

    [Fact]
    public void CalculateTimeCoefficient_WhenTheDeltaIsInsideTheClamp_ShouldDecayExponentially()
    {
        var rate = _faker.Random.Float(0.1f, 10f);
        var delta = _faker.Random.Float(0.001f, MaxDeltaSeconds);

        var coefficient = ExposureAdaptation.CalculateTimeCoefficient(delta, rate);

        coefficient.Should().BeApproximately(1f - MathF.Exp(-delta * rate), 1e-6f);
    }
}
