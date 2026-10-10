using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Graph;

namespace SharpCraft.Engine.Rendering.Tests.Graph;

public class PendingPassNamesTests
{
    private readonly Faker _faker = new();
    private readonly PendingPassNames _pending = new();

    [Fact]
    public void Take_WhenNamesWereRecordedForTheFrame_ShouldReturnThem()
    {
        var frame = _faker.Random.ULong(1, ulong.MaxValue / 2);
        var names = CreateRandomNames();
        _pending.Record(frame, names);

        var taken = _pending.Take(frame);

        taken.Should().Equal(names);
    }

    [Fact]
    public void Take_WhenNoNamesWereRecordedForTheFrame_ShouldReturnNull()
    {
        var frame = _faker.Random.ULong(1, ulong.MaxValue / 2);
        _pending.Record(frame + 1, CreateRandomNames());

        var taken = _pending.Take(frame);

        taken.Should().BeNull();
    }

    [Fact]
    public void Take_WhenAFrameWasTaken_ShouldForgetItAndOlderFramesButKeepNewerOnes()
    {
        var frame = _faker.Random.ULong(2, ulong.MaxValue / 2);
        var newer = CreateRandomNames();
        _pending.Record(frame - 1, CreateRandomNames());
        _pending.Record(frame, CreateRandomNames());
        _pending.Record(frame + 1, newer);
        _pending.Take(frame);

        var remaining = new[] { _pending.Take(frame - 1), _pending.Take(frame), _pending.Take(frame + 1) };

        remaining.Should().BeEquivalentTo(new[] { null, null, newer }, options => options.WithStrictOrdering());
    }

    [Fact]
    public void Take_WhenAnOlderFrameWasSkipped_ShouldStillReturnTheRequestedFrame()
    {
        var frame = _faker.Random.ULong(2, ulong.MaxValue / 2);
        var names = CreateRandomNames();
        _pending.Record(frame - 1, CreateRandomNames());
        _pending.Record(frame, names);

        var taken = _pending.Take(frame);

        taken.Should().Equal(names);
    }

    private string[] CreateRandomNames() =>
        _faker.Lorem.Words(_faker.Random.Int(1, 8));
}
