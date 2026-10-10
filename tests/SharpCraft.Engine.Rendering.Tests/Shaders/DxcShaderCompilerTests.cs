using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.ShaderCompiler;

namespace SharpCraft.Engine.Rendering.Tests.Shaders;

public sealed class DxcShaderCompilerTests : IDisposable
{
    private const string EmptyComputeShader =
        """
        [numthreads(1, 1, 1)]
        void CSMain()
        {
        }
        """;

    private readonly Faker _faker = new();
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("sharpcraft-shaders-");

    [Theory]
    [InlineData(ShaderTarget.Dxil)]
    [InlineData(ShaderTarget.Spirv)]
    public void Compile_WhenHeadersIncludeRelativeToTheIncludingFile_ShouldRecordEveryIncludedFile(ShaderTarget target)
    {
        var outer = WriteSource("Common/Outer.hlsli", "#include \"Nested/Inner.hlsli\"\n");
        var inner = WriteSource("Common/Nested/Inner.hlsli", "static const uint Answer = 1;\n");
        WriteSource("Passes/Probe.hlsl", $"#include \"../Common/Outer.hlsli\"\n{EmptyComputeShader}");
        using var compiler = CreateCompiler([]);

        var result = compiler.Compile(CreateEntry("Passes/Probe.hlsl"), target);

        result.IncludedFiles.Should().BeEquivalentTo(inner, outer);
    }

    [Theory]
    [InlineData(ShaderTarget.Dxil)]
    [InlineData(ShaderTarget.Spirv)]
    public void Compile_WhenAHeaderIsOnlyInAnIncludeDirectory_ShouldResolveItThere(ShaderTarget target)
    {
        var includeDirectory = Directory.CreateDirectory(Path.Combine(_root.FullName, _faker.Lorem.Word()));
        var header = Path.Combine(includeDirectory.FullName, "Probe.hlsli");
        File.WriteAllText(header, "static const uint Answer = 1;\n");
        WriteSource("Passes/Probe.hlsl", $"#include \"Probe.hlsli\"\n{EmptyComputeShader}");
        using var compiler = CreateCompiler([includeDirectory.FullName]);

        var result = compiler.Compile(CreateEntry("Passes/Probe.hlsl"), target);

        result.IncludedFiles.Should().Equal(header);
    }

    [Theory]
    [InlineData(ShaderTarget.Dxil)]
    [InlineData(ShaderTarget.Spirv)]
    public void Compile_WhenSourceHasAnError_ShouldReturnNoBytecodeAndAnErrorAtTheLine(ShaderTarget target)
    {
        var blankLines = _faker.Random.Int(0, 20);
        var path = WriteSource("Broken.hlsl", $"{new string('\n', blankLines)}uint Broken() {{ return undeclared; }}\n{EmptyComputeShader}");
        using var compiler = CreateCompiler([]);

        var result = compiler.Compile(CreateEntry("Broken.hlsl"), target);

        result.Bytecode.Should().BeNull();
        result.Diagnostics.Select(diagnostic => (diagnostic.File, diagnostic.Line, diagnostic.Severity)).Should().Equal((path, blankLines + 1, ShaderDiagnosticSeverity.Error));
    }

    [Fact]
    public void Compile_WhenSpirvUsesAUavCounter_ShouldFailWithAnError()
    {
        var path = WriteSource(
            "Counter.hlsl",
            """
            [numthreads(1, 1, 1)]
            void CSMain(uint id : SV_DispatchThreadID)
            {
                RWStructuredBuffer<uint> items = ResourceDescriptorHeap[0];
                items[items.IncrementCounter()] = id;
            }
            """);
        using var compiler = CreateCompiler([]);

        var result = compiler.Compile(CreateEntry("Counter.hlsl"), ShaderTarget.Spirv);

        result.Bytecode.Should().BeNull();
        result.Diagnostics.Select(diagnostic => (diagnostic.File, diagnostic.Severity)).Should().Equal((path, ShaderDiagnosticSeverity.Error));
    }

    public void Dispose() => _root.Delete(true);

    private DxcShaderCompiler CreateCompiler(IReadOnlyList<string> includeDirectories) => new(new ShaderCompilerOptions(_root.FullName, includeDirectories, false));

    private ShaderManifestEntry CreateEntry(string source) => new(_faker.Lorem.Word(), source, "CSMain", ShaderStage.Compute, []);

    private string WriteSource(string relativePath, string source)
    {
        var path = Path.GetFullPath(Path.Combine(_root.FullName, relativePath));
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? _root.FullName);
        File.WriteAllText(path, source);
        return path;
    }
}
