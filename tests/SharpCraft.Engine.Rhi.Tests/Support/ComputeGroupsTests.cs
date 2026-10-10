using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Support;

public class ComputeGroupsTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Count_WhenTheItemsFillWholeGroups_ShouldReturnTheGroupCount()
    {
        var groupSize = _faker.Random.Int(1, 64);
        var groups = _faker.Random.Int(1, 64);

        var count = ComputeGroups.Count(groups * groupSize, groupSize);

        count.Should().Be(groups);
    }

    [Fact]
    public void Count_WhenTheLastGroupIsPartial_ShouldAddOneGroup()
    {
        var groupSize = _faker.Random.Int(2, 64);
        var groups = _faker.Random.Int(0, 64);

        var count = ComputeGroups.Count((groups * groupSize) + _faker.Random.Int(1, groupSize - 1), groupSize);

        count.Should().Be(groups + 1);
    }
}
