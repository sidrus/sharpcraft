using AwesomeAssertions;
using Bogus;
using System.Runtime.CompilerServices;

namespace SharpCraft.Engine.Rhi.Tests;

public class HandlePoolTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Get_WhenSlotIsLive_ShouldReturnTheItem()
    {
        var pool = new HandlePool<Guid>();
        var first = _faker.Random.Guid();
        var second = _faker.Random.Guid();
        pool.Add(first);
        var slot = pool.Add(second);

        var item = pool.Get(slot);

        item.Should().Be(second);
    }

    [Fact]
    public void Add_AfterRemove_ShouldReuseTheIndexWithTheNextGeneration()
    {
        var pool = new HandlePool<Guid>();
        var slots = Enumerable.Range(0, _faker.Random.Int(2, 8))
            .Select(_ => pool.Add(_faker.Random.Guid()))
            .ToList();
        var removed = _faker.PickRandom(slots);
        pool.Remove(removed);

        var reused = pool.Add(_faker.Random.Guid());

        reused.Should().Be(new PoolSlot(removed.Index, removed.Generation + 1));
    }

    [Fact]
    public void Get_WhenSlotWasRemoved_ShouldThrowStaleHandleException()
    {
        var pool = new HandlePool<Guid>();
        var slot = pool.Add(_faker.Random.Guid());
        pool.Remove(slot);
        pool.Add(_faker.Random.Guid());

        var get = () => pool.Get(slot);

        var thrown = get.Should().Throw<StaleHandleException>().Which;
        new PoolSlot(thrown.Index, thrown.Generation).Should().Be(slot);
    }

    [Fact]
    public void Remove_WhenSlotIsLive_ShouldStopReferencingTheItem()
    {
        var pool = new HandlePool<object>();

        var item = AddThenRemove(pool);
        GC.Collect();
        GC.WaitForPendingFinalizers();

        item.TryGetTarget(out _).Should().BeFalse();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<object> AddThenRemove(HandlePool<object> pool)
    {
        var item = new object();
        pool.Remove(pool.Add(item));
        return new WeakReference<object>(item);
    }
}
