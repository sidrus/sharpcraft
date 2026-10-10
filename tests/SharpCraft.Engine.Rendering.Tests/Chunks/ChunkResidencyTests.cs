using AwesomeAssertions;
using Bogus;
using NSubstitute;
using SharpCraft.Engine.Rendering.Chunks;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Rendering.Tests.Chunks;

public class ChunkResidencyTests
{
    private readonly Faker _faker = new();
    private readonly ChunkResidency<string> _residency = new();

    [Fact]
    public void Set_WhenChunkHasNoValue_ShouldReturnNull()
    {
        var replaced = _residency.Set(Substitute.For<IChunk>(), _faker.Random.Uuid().ToString());

        replaced.Should().BeNull();
    }

    [Fact]
    public void Set_WhenChunkHasValue_ShouldReturnTheReplacedValue()
    {
        var chunk = Substitute.For<IChunk>();
        var first = _faker.Random.Uuid().ToString();
        var second = _faker.Random.Uuid().ToString();
        _residency.Set(chunk, first);

        var replaced = _residency.Set(chunk, second);

        replaced.Should().BeSameAs(first);
        _residency.Values.Should().Equal(second);
    }

    [Fact]
    public void Values_WhenSeveralChunksAreSet_ShouldHoldEachChunkValue()
    {
        var values = Enumerable.Range(0, _faker.Random.Int(2, 10))
            .Select(_ => _faker.Random.Uuid().ToString())
            .ToList();

        foreach (var value in values)
        {
            _residency.Set(Substitute.For<IChunk>(), value);
        }

        _residency.Values.Should().BeEquivalentTo(values);
    }

    [Fact]
    public void Remove_WhenChunkHasValue_ShouldReturnAndForgetTheValue()
    {
        var chunk = Substitute.For<IChunk>();
        var kept = _faker.Random.Uuid().ToString();
        var value = _faker.Random.Uuid().ToString();
        _residency.Set(Substitute.For<IChunk>(), kept);
        _residency.Set(chunk, value);

        var removed = _residency.Remove(chunk);

        removed.Should().BeSameAs(value);
        _residency.Values.Should().Equal(kept);
    }

    [Fact]
    public void Remove_WhenChunkHasNoValue_ShouldReturnNull()
    {
        _residency.Set(Substitute.For<IChunk>(), _faker.Random.Uuid().ToString());

        var removed = _residency.Remove(Substitute.For<IChunk>());

        removed.Should().BeNull();
    }

    [Fact]
    public void Retain_WhenChunksAreNoLongerLoaded_ShouldRemoveAndReturnTheirValues()
    {
        var loaded = Substitute.For<IChunk>();
        var loadedValue = _faker.Random.Uuid().ToString();
        var unloadedValues = Enumerable.Range(0, _faker.Random.Int(1, 5))
            .Select(_ => _faker.Random.Uuid().ToString())
            .ToList();
        _residency.Set(loaded, loadedValue);
        foreach (var value in unloadedValues)
        {
            _residency.Set(Substitute.For<IChunk>(), value);
        }

        var removed = _residency.Retain([loaded, Substitute.For<IChunk>()]);

        removed.Should().BeEquivalentTo(unloadedValues);
        _residency.Values.Should().Equal(loadedValue);
    }

    [Fact]
    public void Retain_WhenEveryChunkIsLoaded_ShouldRemoveNothing()
    {
        var chunk = Substitute.For<IChunk>();
        var value = _faker.Random.Uuid().ToString();
        _residency.Set(chunk, value);

        var removed = _residency.Retain([chunk]);

        removed.Should().BeEmpty();
        _residency.Values.Should().Equal(value);
    }
}
