using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Chunks;

namespace SharpCraft.Engine.Rendering.Tests.Chunks;

public class ChunkUploadBudgetTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void CountFitting_WhenEveryUploadFits_ShouldReturnTheQueueLength()
    {
        var sizes = Enumerable.Range(0, _faker.Random.Int(1, 20))
            .Select(_ => _faker.Random.Long(0, 1_000_000))
            .ToList();

        var count = ChunkUploadBudget.CountFitting(sizes, sizes.Sum());

        count.Should().Be(sizes.Count);
    }

    [Fact]
    public void CountFitting_WhenTheBudgetRunsOut_ShouldStopBeforeTheUploadThatExceedsIt()
    {
        var fitting = Enumerable.Range(0, _faker.Random.Int(1, 10))
            .Select(_ => _faker.Random.Long(1, 1_000_000))
            .ToList();
        var budget = fitting.Sum() + _faker.Random.Long(0, 999);
        long[] sizes = [.. fitting, 1_000, _faker.Random.Long(0, 1_000_000)];

        var count = ChunkUploadBudget.CountFitting(sizes, budget);

        count.Should().Be(fitting.Count);
    }

    [Fact]
    public void CountFitting_WhenTheFirstUploadExceedsTheBudget_ShouldReturnOne()
    {
        var budget = _faker.Random.Long(1, 1_000_000);
        long[] sizes = [budget + _faker.Random.Long(1, 1_000_000), _faker.Random.Long(0, budget)];

        var count = ChunkUploadBudget.CountFitting(sizes, budget);

        count.Should().Be(1);
    }

    [Fact]
    public void CountFitting_WhenNothingIsQueued_ShouldReturnZero()
    {
        var count = ChunkUploadBudget.CountFitting([], _faker.Random.Long(1, 1_000_000));

        count.Should().Be(0);
    }
}
