using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.ShaderCompiler;

namespace SharpCraft.Engine.Rendering.Tests.Shaders;

public class MsBuildDiagnosticFormatterTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Format_WhenDiagnosticIsAnError_ShouldWriteAnSc0001Error()
    {
        var diagnostic = CreateDiagnostic(ShaderDiagnosticSeverity.Error);

        var line = MsBuildDiagnosticFormatter.Format(diagnostic);

        line.Should().Be($"{diagnostic.File}({diagnostic.Line},{diagnostic.Column}): error SC0001: {diagnostic.Message}");
    }

    [Fact]
    public void Format_WhenDiagnosticIsAWarning_ShouldWriteAnSc0002Warning()
    {
        var diagnostic = CreateDiagnostic(ShaderDiagnosticSeverity.Warning);

        var line = MsBuildDiagnosticFormatter.Format(diagnostic);

        line.Should().Be($"{diagnostic.File}({diagnostic.Line},{diagnostic.Column}): warning SC0002: {diagnostic.Message}");
    }

    private ShaderDiagnostic CreateDiagnostic(ShaderDiagnosticSeverity severity) => new(
        _faker.System.FilePath(),
        _faker.Random.Int(1, 500),
        _faker.Random.Int(1, 120),
        severity,
        _faker.Lorem.Sentence());
}
