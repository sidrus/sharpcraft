using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class LabPbrDecodeTests(GpuDeviceFixture fixture)
{
    private const float NormalTolerance = 1e-3f;
    private const float Tolerance = 1e-5f;
    private const float ChannelMaximum = 255f;

    private static readonly ShaderManifestEntry _normal = new("labpbr_normal_cs", "LabPbrDecode.hlsl", "CSNormal", ShaderStage.Compute, []);
    private static readonly ShaderManifestEntry _surface = new("labpbr_surface_cs", "LabPbrDecode.hlsl", "CSSurface", ShaderStage.Compute, []);
    private static readonly ShaderManifestEntry _f0 = new("labpbr_f0_cs", "LabPbrDecode.hlsl", "CSF0", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void DecodeLabPbrNormal_WhenTexelIsNeutral_ShouldPointOutOfTheSurface(GpuBackend backend)
    {
        var normal = DecodeNormal(backend, 128, 128);

        ShouldBeClose(normal, Vector3.Normalize(new Vector3(1f / ChannelMaximum, -1f / ChannelMaximum, MathF.Sqrt(1f - (2f / (ChannelMaximum * ChannelMaximum))))));
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void DecodeLabPbrNormal_WhenGreenIsZero_ShouldPointUpTheFrame(GpuBackend backend)
    {
        var normal = DecodeNormal(backend, 128, 0);

        ShouldBeClose(normal, Vector3.Normalize(new Vector3(1f / ChannelMaximum, 1f, 0f)));
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void DecodeLabPbrNormal_WhenGreenIsFull_ShouldPointDownTheFrame(GpuBackend backend)
    {
        var normal = DecodeNormal(backend, 128, 255);

        ShouldBeClose(normal, Vector3.Normalize(new Vector3(1f / ChannelMaximum, -1f, 0f)));
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void DecodeLabPbrNormal_WhenRedIsFull_ShouldPointAlongTheTangent(GpuBackend backend)
    {
        var normal = DecodeNormal(backend, 255, 128);

        ShouldBeClose(normal, Vector3.Normalize(new Vector3(1f, -1f / ChannelMaximum, 0f)));
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void DecodeLabPbrNormal_ForFakerOcclusionAndHeight_ShouldPassThemThrough(GpuBackend backend)
    {
        var occlusion = _faker.Random.Byte();
        var height = _faker.Random.Byte();
        var constants = CreateConstants(CreateTexel(128, 128, occlusion, height), CreateFakerTexel());

        var normal = Run(backend, _normal, constants);
        var surface = Run(backend, _surface, constants);

        normal.W.Should().BeApproximately(occlusion / ChannelMaximum, Tolerance);
        surface.X.Should().BeApproximately(height / ChannelMaximum, Tolerance);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void DecodeLabPbrSpecular_WhenSmoothnessIsFull_ShouldGiveZeroRoughness(GpuBackend backend)
    {
        var constants = CreateConstants(CreateFakerTexel(), CreateTexel(255, _faker.Random.Byte(), _faker.Random.Byte(), _faker.Random.Byte()));

        var surface = Run(backend, _surface, constants);

        surface.Y.Should().BeApproximately(0f, Tolerance);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void DecodeLabPbrSpecular_WhenGreenIsLinearF0_ShouldGiveGrayDielectricF0(GpuBackend backend)
    {
        var constants = CreateConstants(CreateFakerTexel(), CreateTexel(_faker.Random.Byte(), 10, _faker.Random.Byte(), _faker.Random.Byte()));

        var surface = Run(backend, _surface, constants);
        var f0 = Run(backend, _f0, constants);

        surface.Z.Should().BeApproximately(0f, Tolerance);
        f0.X.Should().BeApproximately(10f / ChannelMaximum, Tolerance);
        f0.Y.Should().BeApproximately(10f / ChannelMaximum, Tolerance);
        f0.Z.Should().BeApproximately(10f / ChannelMaximum, Tolerance);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12, 230)]
    [InlineData(GpuBackend.D3D12, 255)]
    [InlineData(GpuBackend.Vulkan, 230)]
    [InlineData(GpuBackend.Vulkan, 255)]
    public void DecodeLabPbrSpecular_WhenGreenIsMetalCode_ShouldUseAlbedoAsF0(GpuBackend backend, int code)
    {
        var constants = CreateConstants(CreateFakerTexel(), CreateTexel(_faker.Random.Byte(), code, _faker.Random.Byte(), _faker.Random.Byte()));

        var surface = Run(backend, _surface, constants);
        var f0 = Run(backend, _f0, constants);

        surface.Z.Should().BeApproximately(1f, Tolerance);
        f0.X.Should().BeApproximately(constants.Albedo.X, Tolerance);
        f0.Y.Should().BeApproximately(constants.Albedo.Y, Tolerance);
        f0.Z.Should().BeApproximately(constants.Albedo.Z, Tolerance);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12, 254, 1f)]
    [InlineData(GpuBackend.D3D12, 127, 127f / 254f)]
    [InlineData(GpuBackend.D3D12, 255, 0f)]
    [InlineData(GpuBackend.Vulkan, 254, 1f)]
    [InlineData(GpuBackend.Vulkan, 127, 127f / 254f)]
    [InlineData(GpuBackend.Vulkan, 255, 0f)]
    public void DecodeLabPbrSpecular_ForEmissionCode_ShouldGiveLinearEmission(GpuBackend backend, int code, float expected)
    {
        var constants = CreateConstants(CreateFakerTexel(), CreateTexel(_faker.Random.Byte(), _faker.Random.Byte(), _faker.Random.Byte(), code));

        var surface = Run(backend, _surface, constants);

        surface.W.Should().BeApproximately(expected, Tolerance);
    }

    private static Vector4 CreateTexel(int red, int green, int blue, int alpha) =>
        new Vector4(red, green, blue, alpha) / ChannelMaximum;

    private static void ShouldBeClose(Vector3 actual, Vector3 expected)
    {
        actual.X.Should().BeApproximately(expected.X, NormalTolerance);
        actual.Y.Should().BeApproximately(expected.Y, NormalTolerance);
        actual.Z.Should().BeApproximately(expected.Z, NormalTolerance);
    }

    private Vector3 DecodeNormal(GpuBackend backend, int red, int green)
    {
        var decoded = Run(backend, _normal, CreateConstants(CreateTexel(red, green, _faker.Random.Byte(), _faker.Random.Byte()), CreateFakerTexel()));
        return new Vector3(decoded.X, decoded.Y, decoded.Z);
    }

    private Vector4 Run(GpuBackend backend, ShaderManifestEntry entry, LabPbrDecodeConstants constants)
    {
        var device = fixture.GetDevice(backend);
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(new GpuProbe(device).CompileShader(entry)), entry.Name);
        var value = new StorageReadback(device).Read((commands, output) =>
        {
            commands.SetPipeline(pipeline);
            commands.PushConstants(constants with { OutputIndex = output });
            commands.Dispatch(1, 1, 1);
        });
        device.Release(pipeline);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
        return value;
    }

    private LabPbrDecodeConstants CreateConstants(Vector4 normalTexel, Vector4 specularTexel) =>
        new(normalTexel, specularTexel, new Vector3(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float()), 0);

    private Vector4 CreateFakerTexel() =>
        CreateTexel(_faker.Random.Byte(), _faker.Random.Byte(), _faker.Random.Byte(), _faker.Random.Byte());
}
