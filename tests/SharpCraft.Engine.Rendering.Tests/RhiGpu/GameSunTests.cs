using AwesomeAssertions;
using Bogus;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

public class GameSunTests
{
    private const float DegreesPerHour = 15.0f;
    private const float Noon = 12.0f;
    private const float Overhead = 90.0f;
    private const float ToleranceDegrees = 0.05f;

    private readonly Faker _faker = new();

    [Fact]
    public void CalculateElevationDegrees_AtAnyHour_ShouldClimbFifteenDegreesAnHourToOverheadAtNoon()
    {
        var hour = _faker.Random.Float(0.0f, 24.0f);

        var elevation = GameSun.CalculateElevationDegrees(hour);

        elevation.Should().BeApproximately(Overhead - (DegreesPerHour * MathF.Abs(hour - Noon)), ToleranceDegrees);
    }
}
