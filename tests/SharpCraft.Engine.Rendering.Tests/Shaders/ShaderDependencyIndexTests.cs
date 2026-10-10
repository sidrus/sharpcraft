using AwesomeAssertions;
using Bogus;
using SharpCraft.ShaderCompiler;

namespace SharpCraft.Engine.Rendering.Tests.Shaders;

public class ShaderDependencyIndexTests
{
    private readonly Faker _faker = new();
    private readonly string _root;

    public ShaderDependencyIndexTests()
    {
        _root = Path.Combine(Path.GetTempPath(), _faker.Random.AlphaNumeric(12));
    }

    [Fact]
    public void EntriesAffectedBy_WhenSharedHeaderChanges_ShouldReturnEveryEntryIncludingItInOrdinalOrder()
    {
        var header = CreatePath(".hlsli");
        var entries = _faker.Make(3, () => _faker.Random.AlphaNumeric(10)).ToArray();
        var index = new ShaderDependencyIndex();
        foreach (var entry in entries)
        {
            index.Record(entry, CreatePath(".hlsl"), [CreatePath(".hlsli"), header]);
        }

        index.Record(_faker.Random.AlphaNumeric(10), CreatePath(".hlsl"), [CreatePath(".hlsli")]);

        var affected = index.EntriesAffectedBy(header);

        affected.Should().Equal(entries.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EntriesAffectedBy_WhenEntrySourceChanges_ShouldReturnThatEntry()
    {
        var entry = _faker.Random.AlphaNumeric(10);
        var source = CreatePath(".hlsl");
        var index = new ShaderDependencyIndex();
        index.Record(entry, source, [CreatePath(".hlsli")]);
        index.Record(_faker.Random.AlphaNumeric(10), CreatePath(".hlsl"), [CreatePath(".hlsli")]);

        var affected = index.EntriesAffectedBy(source);

        affected.Should().Equal(entry);
    }

    [Fact]
    public void EntriesAffectedBy_WhenPathIsUnrelated_ShouldReturnEmpty()
    {
        var index = new ShaderDependencyIndex();
        index.Record(_faker.Random.AlphaNumeric(10), CreatePath(".hlsl"), [CreatePath(".hlsli")]);

        var affected = index.EntriesAffectedBy(CreatePath(".hlsli"));

        affected.Should().BeEmpty();
    }

    [Fact]
    public void EntriesAffectedBy_WhenEntryWasRecordedAgain_ShouldIgnoreItsPreviousIncludes()
    {
        var entry = _faker.Random.AlphaNumeric(10);
        var source = CreatePath(".hlsl");
        var droppedHeader = CreatePath(".hlsli");
        var index = new ShaderDependencyIndex();
        index.Record(entry, source, [droppedHeader]);
        index.Record(entry, source, [CreatePath(".hlsli")]);

        var affected = index.EntriesAffectedBy(droppedHeader);

        affected.Should().BeEmpty();
    }

    [Fact]
    public void EntriesAffectedBy_WhenPathDiffersOnlyInCase_ShouldMatch()
    {
        var entry = _faker.Random.AlphaNumeric(10);
        var header = CreatePath(".hlsli");
        var index = new ShaderDependencyIndex();
        index.Record(entry, CreatePath(".hlsl"), [header.ToLowerInvariant()]);

        var affected = index.EntriesAffectedBy(header.ToUpperInvariant());

        affected.Should().Equal(entry);
    }

    [Fact]
    public void EntriesAffectedBy_WhenPathHasRelativeSegments_ShouldMatch()
    {
        var entry = _faker.Random.AlphaNumeric(10);
        var header = CreatePath(".hlsli");
        var detour = Path.Combine(
            Path.GetDirectoryName(header) ?? _root,
            _faker.Random.AlphaNumeric(6),
            "..",
            Path.GetFileName(header));
        var index = new ShaderDependencyIndex();
        index.Record(entry, CreatePath(".hlsl"), [header]);

        var affected = index.EntriesAffectedBy(detour);

        affected.Should().Equal(entry);
    }

    private string CreatePath(string extension) =>
        Path.Combine(_root, _faker.Random.AlphaNumeric(8), _faker.Random.AlphaNumeric(8) + extension);
}
