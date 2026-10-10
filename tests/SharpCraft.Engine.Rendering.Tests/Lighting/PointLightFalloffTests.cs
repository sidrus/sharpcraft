using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Lighting;

public class PointLightFalloffTests
{
    private const float MaxNearDistance = 2.0f;
    private const float MinFarRange = 1000.0f;
    private const float FloatTolerance = 1e-4f;

    private readonly Faker _faker = new();

    [Fact]
    public void Calculate_WhenTheDistanceEqualsTheRange_ShouldBeZero()
    {
        var range = _faker.Random.Float(0.5f, 50.0f);

        var falloff = PointLightFalloff.Calculate(range, range);

        falloff.Should().Be(0.0f);
    }

    [Fact]
    public void Calculate_WhenTheDistanceIsBeyondTheRange_ShouldBeZero()
    {
        var range = _faker.Random.Float(0.5f, 50.0f);
        var distance = range * _faker.Random.Float(1.01f, 4.0f);

        var falloff = PointLightFalloff.Calculate(distance, range);

        falloff.Should().Be(0.0f);
    }

    [Fact]
    public void Calculate_WhenTheRangeIsFarLargerThanTheDistance_ShouldFallByAboutFourWhenTheDistanceDoubles()
    {
        var distance = _faker.Random.Float(0.1f, MaxNearDistance);
        var range = _faker.Random.Float(MinFarRange, 5000.0f);
        var window = 2.0f * MaxNearDistance / MinFarRange;
        var windowLoss = 1.0f - MathF.Pow(1.0f - MathF.Pow(window, 4.0f), 2.0f);

        var ratio = PointLightFalloff.Calculate(distance, range) / PointLightFalloff.Calculate(2.0f * distance, range);

        ratio.Should().BeApproximately(4.0f, (4.0f * windowLoss) + FloatTolerance);
    }

    [Fact]
    public void Calculate_WhenTheDistanceIsZero_ShouldClampToTheOneCentimeterFloor()
    {
        var range = _faker.Random.Float(0.5f, 50.0f);

        var falloff = PointLightFalloff.Calculate(0.0f, range);

        falloff.Should().BeApproximately(1.0f / (0.01f * 0.01f), 1e-2f);
    }
}
