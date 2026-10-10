using AwesomeAssertions;
using Bogus;

namespace SharpCraft.Client.Tests;

public class RendererArgumentsTests
{
    private readonly Faker _faker = new();

    [Theory]
    [InlineData("auto", RendererChoice.Auto)]
    [InlineData("d3d12", RendererChoice.D3D12)]
    [InlineData("vulkan", RendererChoice.Vulkan)]
    public void Parse_WhenRendererIsNamed_ShouldReturnTheNamedChoice(string value, RendererChoice expected)
    {
        var args = new[] { _faker.Lorem.Word(), "--renderer", value };

        var choice = RendererArguments.Parse(args);

        choice.Should().Be(expected);
    }

    [Fact]
    public void Parse_WhenRendererFlagIsAbsent_ShouldReturnAuto()
    {
        var args = _faker.Lorem.Words();

        var choice = RendererArguments.Parse(args);

        choice.Should().Be(RendererChoice.Auto);
    }

    [Fact]
    public void Parse_WhenRendererValueIsMissing_ShouldThrowArgumentException()
    {
        var args = new[] { _faker.Lorem.Word(), "--renderer" };

        var parse = () => RendererArguments.Parse(args);

        parse.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Parse_WhenRendererValueIsUnknown_ShouldThrowArgumentException()
    {
        var args = new[] { "--renderer", _faker.Random.AlphaNumeric(12) };

        var parse = () => RendererArguments.Parse(args);

        parse.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Parse_WhenRendererIsLegacyGl_ShouldThrowArgumentException()
    {
        var args = new[] { "--renderer", "legacy-gl" };

        var parse = () => RendererArguments.Parse(args);

        parse.Should().Throw<ArgumentException>();
    }
}
