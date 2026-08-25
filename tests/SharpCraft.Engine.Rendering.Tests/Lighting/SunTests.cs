using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Lighting;

public class SunTests
{
    private const float Noon = MathF.PI * 1.5f;
    private const float Sunrise = MathF.PI;
    private const float Midnight = MathF.PI * 0.5f;

    [Fact]
    public void OnUpdate_WhenSunIsAtNoon_ShouldPointStraightDown()
    {
        var lighting = new LightingSystem();
        var sun = new Sun(new FakeWorldTime { SunAngle = Noon }, lighting);

        sun.OnUpdate(0.016);

        lighting.Sun.Direction.Y.Should().BeApproximately(-1.0f, 1e-5f);
    }

    [Fact]
    public void OnUpdate_WhenSunIsAtNoon_ShouldSetIlluminanceToMiddayDaylight()
    {
        var lighting = new LightingSystem();
        var sun = new Sun(new FakeWorldTime { SunAngle = Noon }, lighting);

        sun.OnUpdate(0.016);

        lighting.Sun.IlluminanceLux.Should().BeInRange(81000.0f, 105000.0f);
    }

    [Fact]
    public void OnUpdate_WhenSunSitsOnTheHorizon_ShouldSetIlluminanceToTwilightLevels()
    {
        var lighting = new LightingSystem();
        var sun = new Sun(new FakeWorldTime { SunAngle = Sunrise }, lighting);

        sun.OnUpdate(0.016);

        lighting.Sun.IlluminanceLux.Should().BeInRange(10.0f, 1000.0f);
    }

    [Fact]
    public void OnUpdate_WhenSunIsBelowTheHorizon_ShouldSetIlluminanceToZero()
    {
        var lighting = new LightingSystem();
        var sun = new Sun(new FakeWorldTime { SunAngle = Midnight }, lighting);

        sun.OnUpdate(0.016);

        lighting.Sun.IlluminanceLux.Should().Be(0.0f);
    }

    [Fact]
    public void OnUpdate_WhenSunClimbsHigher_ShouldRaiseIlluminance()
    {
        var lighting = new LightingSystem();
        var low = new Sun(new FakeWorldTime { SunAngle = MathF.PI * 1.1f }, lighting);
        low.OnUpdate(0.016);
        var lowIlluminance = lighting.Sun.IlluminanceLux;

        var high = new Sun(new FakeWorldTime { SunAngle = MathF.PI * 1.3f }, lighting);
        high.OnUpdate(0.016);

        lighting.Sun.IlluminanceLux.Should().BeGreaterThan(lowIlluminance);
    }
}
