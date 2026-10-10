using AwesomeAssertions;
using Bogus;

namespace SharpCraft.Engine.Rhi.Tests;

public class DescriptorAllocatorTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Allocate_WhenEveryIndexIsTaken_ShouldThrowDescriptorHeapExhaustedException()
    {
        var capacity = _faker.Random.Int(1, 64);
        var allocator = new DescriptorAllocator(capacity);
        for (var i = 0; i < capacity; i++)
        {
            allocator.Allocate();
        }

        var allocate = () => allocator.Allocate();

        allocate.Should().Throw<DescriptorHeapExhaustedException>().Which.Capacity.Should().Be(capacity);
    }

    [Fact]
    public void Allocate_AfterFree_ShouldReturnTheFreedIndex()
    {
        var allocator = new DescriptorAllocator(_faker.Random.Int(16, 64));
        var allocated = Enumerable.Range(0, _faker.Random.Int(4, 16))
            .Select(_ => allocator.Allocate())
            .ToList();
        var freed = _faker.PickRandom(allocated, 2).ToList();
        allocator.Free(freed[0]);
        allocator.Free(freed[1]);

        var reused = allocator.Allocate();

        reused.Should().Be(freed[1]);
    }

    [Fact]
    public void Free_WhenIndexIsNotAllocated_ShouldThrowInvalidOperationException()
    {
        var allocator = new DescriptorAllocator(_faker.Random.Int(16, 64));
        var allocated = Enumerable.Range(0, _faker.Random.Int(1, 8))
            .Select(_ => allocator.Allocate())
            .ToList();
        var freed = _faker.PickRandom(allocated);
        allocator.Free(freed);

        var free = () => allocator.Free(freed);

        free.Should().Throw<InvalidOperationException>();
    }
}
