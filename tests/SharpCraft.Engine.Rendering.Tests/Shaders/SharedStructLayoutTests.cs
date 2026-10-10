using System.Reflection;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;
using SharpCraft.ShaderCompiler;

namespace SharpCraft.Engine.Rendering.Tests.Shaders;

public sealed class SharedStructLayoutTests : IDisposable
{
    private const string BufferName = "g_Probe";

    private static readonly string _renderingShaders = Path.Combine(AppContext.BaseDirectory, "RenderingShaders");

    private readonly Faker _faker = new();
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("sharpcraft-layout-");

    public static TheoryData<string, ShaderTarget> SharedStructs
    {
        get
        {
            var data = new TheoryData<string, ShaderTarget>();
            foreach (var header in Directory.EnumerateFiles(Path.Combine(_renderingShaders, "Shared"), "*.hlsli").Order())
            {
                data.Add(Path.GetFileNameWithoutExtension(header), ShaderTarget.Dxil);
                data.Add(Path.GetFileNameWithoutExtension(header), ShaderTarget.Spirv);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(SharedStructs))]
    public void ReflectConstantBuffer_WhenASharedStructIsBound_ShouldMatchItsCSharpMirror(string structName, ShaderTarget target)
    {
        var mirror = FindMirror(structName);
        var fields = mirror.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var probe = WriteProbe(structName, fields[0].Name);
        using var compiler = new DxcShaderCompiler(new ShaderCompilerOptions(_root.FullName, [_renderingShaders], false));

        var result = compiler.Compile(new ShaderManifestEntry(_faker.Lorem.Word(), probe, "CSMain", ShaderStage.Compute, []), target);

        result.Diagnostics.Should().BeEmpty();
        var code = result.Bytecode?.Code ?? [];
        var members = target == ShaderTarget.Dxil ? ShaderStructReflector.ReflectDxil(code, BufferName) : ShaderStructReflector.ReflectSpirv(code, BufferName);
        members.Should().Equal(fields.Select(field => new ReflectedMember(field.Name, (int)Marshal.OffsetOf(mirror, field.Name), Marshal.SizeOf(field.FieldType))));
    }

    public void Dispose() => _root.Delete(true);

    private static Type FindMirror(string structName) =>
        typeof(ImGuiConstants).Assembly
            .GetTypes()
            .SingleOrDefault(type => type.IsValueType && type.Name == structName)
        ?? throw new InvalidOperationException($"Shared/{structName}.hlsli has no C# mirror struct named {structName} in SharpCraft.Engine.Rendering.");

    private string WriteProbe(string structName, string firstMember)
    {
        var fileName = $"{structName}Probe.hlsl";
        File.WriteAllText(
            Path.Combine(_root.FullName, fileName),
            $$"""
            #include "Common/Bindless.hlsli"
            #include "Shared/{{structName}}.hlsli"

            CONSTANT_BUFFER({{structName}}, {{BufferName}});

            [numthreads(1, 1, 1)]
            void CSMain()
            {
                RWByteAddressBuffer output = ResourceDescriptorHeap[0];
                output.Store(0, {{BufferName}}.{{firstMember}});
            }
            """);
        return fileName;
    }
}
