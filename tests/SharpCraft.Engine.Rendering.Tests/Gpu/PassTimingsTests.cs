using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

public class PassTimingsTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void FromTimestamps_WhenTicksAreOrdered_ShouldConvertEachPassSpanToMilliseconds()
    {
        var passNames = _faker.Make(3, () => _faker.Hacker.Noun()).ToArray();
        var spans = _faker.Make(3, () => (ulong)_faker.Random.UInt(1, 10_000_000)).ToArray();
        var ticks = new List<ulong>();
        foreach (var span in spans)
        {
            var begin = _faker.Random.ULong(0, 1UL << 40);
            ticks.Add(begin);
            ticks.Add(begin + span);
        }

        var period = _faker.Random.Double(0.01, 100.0);

        var timings = PassTimings.FromTimestamps(passNames, ticks, period);

        timings.Should().Equal(passNames.Select((name, index) => new PassTiming(name, spans[index] * period / 1e6)));
    }

    [Fact]
    public void FromTimestamps_WhenEndTickPrecedesBeginTick_ShouldReportZeroMilliseconds()
    {
        var name = _faker.Hacker.Noun();
        var begin = _faker.Random.ULong(1_000, 1UL << 40);
        var end = begin - _faker.Random.ULong(1, 999);

        var timings = PassTimings.FromTimestamps([name], [begin, end], _faker.Random.Double(0.01, 100.0));

        timings.Should().Equal(new PassTiming(name, 0.0));
    }

    [Fact]
    public void FromTimestamps_WhenNoPassesRan_ShouldReturnEmpty()
    {
        var timings = PassTimings.FromTimestamps([], [], _faker.Random.Double(0.01, 100.0));

        timings.Should().BeEmpty();
    }

    [Fact]
    public void FromTimestamps_WhenTicksAreShort_ShouldThrow()
    {
        var passNames = _faker.Make(2, () => _faker.Hacker.Noun()).ToArray();
        var ticks = _faker.Make(3, () => _faker.Random.ULong()).ToArray();

        var act = () => PassTimings.FromTimestamps(passNames, ticks, _faker.Random.Double(0.01, 100.0));

        act.Should().Throw<ArgumentException>();
    }
}
