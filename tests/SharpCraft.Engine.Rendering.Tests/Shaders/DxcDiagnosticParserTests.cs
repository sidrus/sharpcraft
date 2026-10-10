using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.ShaderCompiler;

namespace SharpCraft.Engine.Rendering.Tests.Shaders;

public class DxcDiagnosticParserTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Parse_WhenOutputHasAnErrorWithSourceEcho_ShouldReturnTheErrorAtItsLocation()
    {
        var expected = CreateDiagnostic(ShaderDiagnosticSeverity.Error);
        var output = string.Join(
            '\n',
            $"{expected.File}:{expected.Line}:{expected.Column}: error: {expected.Message}",
            $"    {_faker.Lorem.Word()};",
            "    ^");

        var diagnostics = DxcDiagnosticParser.Parse(output);

        diagnostics.Should().Equal(expected);
    }

    [Fact]
    public void Parse_WhenOutputHasAWarning_ShouldReturnAWarning()
    {
        var expected = CreateDiagnostic(ShaderDiagnosticSeverity.Warning);

        var diagnostics = DxcDiagnosticParser.Parse($"{expected.File}:{expected.Line}:{expected.Column}: warning: {expected.Message}\r\n");

        diagnostics.Should().Equal(expected);
    }

    [Fact]
    public void Parse_WhenOutputHasAFatalError_ShouldReturnAnError()
    {
        var expected = CreateDiagnostic(ShaderDiagnosticSeverity.Error);

        var diagnostics = DxcDiagnosticParser.Parse($"{expected.File}:{expected.Line}:{expected.Column}: fatal error: {expected.Message}");

        diagnostics.Should().Equal(expected);
    }

    [Fact]
    public void Parse_WhenOutputHasANote_ShouldIgnoreTheNote()
    {
        var expected = CreateDiagnostic(ShaderDiagnosticSeverity.Error);
        var output = string.Join(
            '\n',
            $"{expected.File}:{expected.Line}:{expected.Column}: error: {expected.Message}",
            $"{expected.File}:{_faker.Random.Int(1, 500)}:{_faker.Random.Int(1, 120)}: note: {_faker.Lorem.Sentence()}");

        var diagnostics = DxcDiagnosticParser.Parse(output);

        diagnostics.Should().Equal(expected);
    }

    [Fact]
    public void Parse_WhenAnErrorHasNoLocation_ShouldReturnAnErrorWithNoFileOrPosition()
    {
        var message = _faker.Lorem.Sentence();

        var diagnostics = DxcDiagnosticParser.Parse($"error: {message}");

        diagnostics.Should().Equal(new ShaderDiagnostic(string.Empty, 0, 0, ShaderDiagnosticSeverity.Error, message));
    }

    private ShaderDiagnostic CreateDiagnostic(ShaderDiagnosticSeverity severity) => new(
        $@"{_faker.Random.Char('C', 'Z')}:\{_faker.Lorem.Word()}\{_faker.Lorem.Word()}.hlsl",
        _faker.Random.Int(1, 500),
        _faker.Random.Int(1, 120),
        severity,
        _faker.Lorem.Sentence());
}
