using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Shaders;
using Silk.NET.OpenGL;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

[Collection("gpu")]
[Trait("Category", "Gpu")]
public class ShaderCompilationTests(GlContextFixture context)
{
    public static TheoryData<string> PassShaders()
    {
        var data = new TheoryData<string>();
        foreach (var path in Directory.EnumerateFiles(PassesDirectory))
        {
            if (ShaderTypeOf(path) is not null)
            {
                data.Add(Path.GetFileName(path));
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(PassShaders))]
    public void Compile_ForAShippedPassShader_ShouldReportNoErrors(string fileName)
    {
        var path = Path.Combine(PassesDirectory, fileName);
        var shaderType = ShaderTypeOf(path)
            ?? throw new InvalidOperationException($"{fileName} is not a shader.");

        var preprocessor = new ShaderPreprocessor(p => File.Exists(p) ? File.ReadAllText(p) : null);
        var source = preprocessor.Process(File.ReadAllText(path), PassesDirectory);

        var gl = context.Gl;
        var shader = gl.CreateShader(shaderType);
        try
        {
            gl.ShaderSource(shader, source);
            gl.CompileShader(shader);
            gl.GetShader(shader, ShaderParameterName.CompileStatus, out var status);

            var log = status == 0 ? gl.GetShaderInfoLog(shader) : string.Empty;

            log.Should().BeEmpty();
        }
        finally
        {
            gl.DeleteShader(shader);
        }
    }

    private static string PassesDirectory => Path.Combine(AppContext.BaseDirectory, "Assets", "Shaders", "Passes");

    private static ShaderType? ShaderTypeOf(string path) => Path.GetExtension(path) switch
    {
        ".vert" => ShaderType.VertexShader,
        ".frag" => ShaderType.FragmentShader,
        ".comp" => ShaderType.ComputeShader,
        _ => null
    };
}
