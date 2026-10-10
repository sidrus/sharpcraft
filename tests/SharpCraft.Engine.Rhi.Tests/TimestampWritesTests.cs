using AwesomeAssertions;
using Bogus;

namespace SharpCraft.Engine.Rhi.Tests;

public class TimestampWritesTests
{
    private const int LastSlot = TimestampQueries.Capacity - 1;
    private const int FullWidth = 64;

    private static readonly int[] _scattered = [0, 3, 4, 5, 9, LastSlot];

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(-1)]
    [InlineData(TimestampQueries.Capacity)]
    public void Add_WhenIndexIsOutsideTheCapacity_ShouldThrowArgumentOutOfRange(int index)
    {
        var writes = new TimestampWrites();

        var add = () => writes.Add(index);

        add.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void FindRuns_WhenSlotsAreWrittenOutOfOrderWithGaps_ShouldReturnAscendingContiguousRuns()
    {
        var writes = new TimestampWrites();
        foreach (var index in _faker.Random.Shuffle(_scattered))
        {
            writes.Add(index);
        }

        var runs = writes.FindRuns();

        runs.Should().Equal(new QueryRange(0, 1), new QueryRange(3, 3), new QueryRange(9, 1), new QueryRange(LastSlot, 1));
    }

    [Fact]
    public void FindRuns_WhenASlotIsWrittenTwice_ShouldCountItOnce()
    {
        var writes = new TimestampWrites();
        var index = _faker.Random.Int(0, LastSlot);
        writes.Add(index);
        writes.Add(index);

        var runs = writes.FindRuns();

        runs.Should().Equal(new QueryRange(index, 1));
    }

    [Fact]
    public void FindRuns_AfterClear_ShouldReturnNoRuns()
    {
        var writes = new TimestampWrites();
        writes.Add(_faker.Random.Int(0, LastSlot));
        writes.Clear();

        var runs = writes.FindRuns();

        runs.Should().BeEmpty();
    }

    [Fact]
    public void Collect_WhenSomeSlotsAreWritten_ShouldKeepTheirValuesAndZeroEveryOtherSlot()
    {
        var writes = new TimestampWrites();
        var values = Enumerable.Range(0, TimestampQueries.Capacity)
            .Select(_ => _faker.Random.ULong(1))
            .ToArray();
        var written = _faker.PickRandom(Enumerable.Range(0, TimestampQueries.Capacity), _faker.Random.Int(1, 16))
            .ToHashSet();
        foreach (var index in written)
        {
            writes.Add(index);
        }

        var ticks = writes.Collect(values, FullWidth);

        var expected = Enumerable.Range(0, TimestampQueries.Capacity)
            .Select(index => written.Contains(index) ? values[index] : 0UL);
        ticks.Should().Equal(expected);
    }

    [Fact]
    public void Collect_WhenValidBitsAreBelow64_ShouldClearTheBitsAbove()
    {
        var writes = new TimestampWrites();
        var index = _faker.Random.Int(0, LastSlot);
        var low = _faker.Random.ULong(0, (1UL << 36) - 1);
        var values = new ulong[TimestampQueries.Capacity];
        values[index] = (_faker.Random.ULong(1, 1000) << 36) | low;
        writes.Add(index);

        var ticks = writes.Collect(values, 36);

        ticks[index].Should().Be(low);
    }

    [Fact]
    public void Collect_WhenAFrameWroteNothing_ShouldReturnCapacityZeros()
    {
        var writes = new TimestampWrites();
        var values = Enumerable.Range(0, TimestampQueries.Capacity)
            .Select(_ => _faker.Random.ULong())
            .ToArray();

        var ticks = writes.Collect(values, FullWidth);

        ticks.Should().Equal(new ulong[TimestampQueries.Capacity]);
    }
}
