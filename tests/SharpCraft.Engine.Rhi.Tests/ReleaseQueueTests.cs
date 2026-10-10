using AwesomeAssertions;
using Bogus;

namespace SharpCraft.Engine.Rhi.Tests;

public class ReleaseQueueTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Retire_WhenTheFenceCoversSomeItems_ShouldReturnOnlyThoseItems()
    {
        var queue = new ReleaseQueue<Guid>();
        var completed = _faker.Random.ULong(1, 1000);
        var atFence = _faker.Random.Guid();
        var pending = _faker.Random.Guid();
        var beforeFence = _faker.Random.Guid();
        queue.Enqueue(atFence, completed);
        queue.Enqueue(pending, completed + 1);
        queue.Enqueue(beforeFence, completed - 1);

        var retired = queue.Retire(completed);

        retired.Should().Equal(atFence, beforeFence);
    }

    [Fact]
    public void Retire_WhenCalledAgainWithTheSameFence_ShouldReturnNothing()
    {
        var queue = new ReleaseQueue<Guid>();
        var completed = _faker.Random.ULong(1, 1000);
        queue.Enqueue(_faker.Random.Guid(), completed);
        queue.Enqueue(_faker.Random.Guid(), completed + 1);
        queue.Retire(completed);

        var retired = queue.Retire(completed);

        retired.Should().BeEmpty();
    }
}
