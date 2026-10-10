using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Universe;
using System.Globalization;

namespace SharpCraft.Engine.Tests.Universe;

public class WorldTimeTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void SetHour_WhenHourIsAnyTimeOfDay_ShouldReadThatHourAndMinute()
    {
        var hours = _faker.Random.Int(0, 23);
        var minutes = _faker.Random.Int(0, 59);
        var worldTime = new WorldTime { DayDurationInMinutes = _faker.Random.Float(1f, 120f) };

        worldTime.SetHour(MidMinute(hours, minutes));

        worldTime.FormattedTime.Should().Be(Formatted(hours, minutes));
    }

    [Fact]
    public void SetHour_WhenHourIsBeforeSixAm_ShouldReadThatHourAndMinute()
    {
        var hours = _faker.Random.Int(0, 5);
        var minutes = _faker.Random.Int(0, 59);
        var worldTime = new WorldTime { DayDurationInMinutes = _faker.Random.Float(1f, 120f) };

        worldTime.SetHour(MidMinute(hours, minutes));

        worldTime.FormattedTime.Should().Be(Formatted(hours, minutes));
    }

    [Fact]
    public void SetHour_WhenHourIsAnyTimeOfDay_ShouldMeasureNormalizedTimeFromSixAm()
    {
        var hour = _faker.Random.Float(0f, 23.99f);
        var worldTime = new WorldTime { DayDurationInMinutes = _faker.Random.Float(1f, 120f) };

        worldTime.SetHour(hour);

        worldTime.NormalizedTime.Should().BeApproximately((hour + 18f) % 24f / 24f, 0.0001f);
    }

    private static float MidMinute(int hours, int minutes) => hours + (minutes + 0.5f) / 60f;

    private static string Formatted(int hours, int minutes) =>
        new DateTime(2000, 1, 1, hours, minutes, 0).ToString("hh:mm tt", CultureInfo.InvariantCulture);
}
