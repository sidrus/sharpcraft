using AwesomeAssertions;
using Bogus;
using System.Globalization;

namespace SharpCraft.Client.Tests;

public class SmokeArgumentsTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Parse_WhenFrameCountIsGiven_ShouldReturnThatCount()
    {
        var frames = _faker.Random.Int(1, 10_000);
        var args = new[] { _faker.Lorem.Word(), "--smoke-frames", frames.ToString(CultureInfo.InvariantCulture) };

        var parsed = SmokeArguments.Parse(args);

        parsed.Should().Be(frames);
    }

    [Fact]
    public void Parse_WhenFlagIsAbsent_ShouldReturnNull()
    {
        var args = _faker.Lorem.Words();

        var parsed = SmokeArguments.Parse(args);

        parsed.Should().BeNull();
    }

    [Fact]
    public void Parse_WhenValueIsMissing_ShouldThrowArgumentException()
    {
        var args = new[] { _faker.Lorem.Word(), "--smoke-frames" };

        var parse = () => SmokeArguments.Parse(args);

        parse.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("many")]
    public void Parse_WhenValueIsNotAPositiveInteger_ShouldThrowArgumentException(string value)
    {
        var args = new[] { "--smoke-frames", value };

        var parse = () => SmokeArguments.Parse(args);

        parse.Should().Throw<ArgumentException>();
    }
}
