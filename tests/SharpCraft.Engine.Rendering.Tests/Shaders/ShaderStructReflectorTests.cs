using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.ShaderCompiler;

namespace SharpCraft.Engine.Rendering.Tests.Shaders;

public sealed class ShaderStructReflectorTests : IDisposable
{
    private const string ProbeSource =
        """
        #include "Common/Bindless.hlsli"

        struct Probe
        {
            float4x4 Transform;
            float3 Direction;
            float Scale;
            float4 Cascades[4];
            float Weights[3];
            float3x2 Small;
        };

        CONSTANT_BUFFER(Probe, g_Probe);

        [numthreads(1, 1, 1)]
        void CSMain()
        {
            RWByteAddressBuffer output = ResourceDescriptorHeap[0];
            output.Store(0, g_Probe.Scale);
        }
        """;

    private static readonly ReflectedMember[] _expectedMembers =
    [
        new("Transform", 0, 64),
        new("Direction", 64, 12),
        new("Scale", 76, 4),
        new("Cascades", 80, 64),
        new("Weights", 144, 48),
        new("Small", 192, 48)
    ];

    private static readonly string _renderingShaders = Path.Combine(AppContext.BaseDirectory, "RenderingShaders");

    private readonly Faker _faker = new();
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("sharpcraft-reflect-");

    [Theory]
    [InlineData(ShaderTarget.Dxil)]
    [InlineData(ShaderTarget.Spirv)]
    public void Reflect_WhenMembersAreMatricesAndArrays_ShouldPadEveryElementAndRowToARegister(ShaderTarget target)
    {
        File.WriteAllText(Path.Combine(_root.FullName, "Probe.hlsl"), ProbeSource);
        using var compiler = new DxcShaderCompiler(new ShaderCompilerOptions(_root.FullName, [_renderingShaders], false));

        var result = compiler.Compile(new ShaderManifestEntry(_faker.Lorem.Word(), "Probe.hlsl", "CSMain", ShaderStage.Compute, []), target);

        result.Diagnostics.Should().BeEmpty();
        var code = result.Bytecode?.Code ?? [];
        var members = target == ShaderTarget.Dxil ? ShaderStructReflector.ReflectDxil(code, "g_Probe") : ShaderStructReflector.ReflectSpirv(code, "g_Probe");
        members.Should().Equal(_expectedMembers);
    }

    public void Dispose() => _root.Delete(true);
}
