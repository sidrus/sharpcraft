using AwesomeAssertions;
using Bogus;

namespace SharpCraft.Client.Tests;

public class SceneArgumentsTests
{
    private readonly Faker _faker = new();

    [Theory]
    [InlineData("noon")]
    [InlineData("dawn")]
    [InlineData("night")]
    [InlineData("cave")]
    [InlineData("underwater")]
    public void Parse_WhenSceneIsNamed_ShouldReturnThePresetWithThatName(string name)
    {
        var args = new[] { _faker.Lorem.Word(), "--scene", name };

        var preset = SceneArguments.Parse(args);

        (preset?.Name).Should().Be(name);
    }

    [Fact]
    public void Parse_WhenSceneFlagIsAbsent_ShouldReturnNull()
    {
        var args = _faker.Lorem.Words();

        var preset = SceneArguments.Parse(args);

        preset.Should().BeNull();
    }

    [Fact]
    public void Parse_WhenSceneValueIsMissing_ShouldThrowArgumentException()
    {
        var args = new[] { _faker.Lorem.Word(), "--scene" };

        var parse = () => SceneArguments.Parse(args);

        parse.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Parse_WhenSceneValueIsUnknown_ShouldThrowArgumentException()
    {
        var args = new[] { "--scene", _faker.Random.AlphaNumeric(12) };

        var parse = () => SceneArguments.Parse(args);

        parse.Should().Throw<ArgumentException>();
    }
}
