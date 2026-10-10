using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class FurnaceTests(GpuDeviceFixture fixture)
{
    private const float FurnaceRadiance = 4.0f;
    private const float Tolerance = 0.01f;
    private const int CubeSize = 32;
    private const int PrefilterMips = 5;
    private const int DfgSize = 256;
    private const int GroupSize = 8;
    private const int Faces = TextureDescValidator.CubeFaces;

    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly ShaderManifestEntry _furnace = new("furnace_cs", "Furnace.hlsl", "CSMain", ShaderStage.Compute, []);
    private static readonly ComputePipelineKey _dfg = new("ibl_dfg_cs");

    public static TheoryData<GpuBackend, float> Roughnesses { get; } = BackendTheoryData.CrossWith([0.0f, 0.15f, 0.35f, 0.5f, 0.75f, 1.0f]);

    public static TheoryData<GpuBackend, float> Radiances { get; } = BackendTheoryData.CrossWith([0.001f, 1000.0f]);

    public static TheoryData<GpuBackend, float> Albedos { get; } = BackendTheoryData.CrossWith([0.18f, 0.5f, 0.81f]);

    [Theory]
    [MemberData(nameof(Roughnesses))]
    public void EvaluateIBL_WhenDielectricSitsInAWhiteFurnace_ShouldReturnTheEnvironmentRadiance(GpuBackend backend, float roughness)
    {
        var lit = Shade(backend, new FurnaceSurface(1.0f, 0.0f, roughness), FurnaceRadiance);

        lit.Should().BeApproximately(FurnaceRadiance, FurnaceRadiance * Tolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(Roughnesses))]
    public void EvaluateIBL_WhenMetalSitsInAWhiteFurnace_ShouldReturnTheEnvironmentRadiance(GpuBackend backend, float roughness)
    {
        var lit = Shade(backend, new FurnaceSurface(1.0f, 1.0f, roughness), FurnaceRadiance);

        lit.Should().BeApproximately(FurnaceRadiance, FurnaceRadiance * Tolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(Radiances))]
    public void EvaluateIBL_WhenFurnaceRadianceChanges_ShouldScaleLinearlyWithIt(GpuBackend backend, float radiance)
    {
        var lit = Shade(backend, new FurnaceSurface(1.0f, 0.0f, 0.5f), radiance);

        lit.Should().BeApproximately(radiance, radiance * Tolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(Albedos))]
    public void EvaluateIBL_WhenDielectricAbsorbsPartOfTheFurnace_ShouldNeverReturnMoreThanItReceived(GpuBackend backend, float albedo)
    {
        var lit = Shade(backend, new FurnaceSurface(albedo, 0.0f, 0.5f), FurnaceRadiance);

        lit.Should().BeLessThan(FurnaceRadiance * (1.0f + Tolerance));
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static ProbeTexture CreateUniformCube(GpuProbe probe, float radiance, int mipCount)
    {
        var cube = probe.CreateTexture(new TextureDesc(
            CubeSize,
            CubeSize,
            mipCount,
            Format.Rgba16Float,
            TextureUsage.ShaderResource | TextureUsage.CopyDest,
            TextureDimension.Cube,
            Faces));
        var texel = new[] { (Half)radiance, (Half)radiance, (Half)radiance, Half.One };
        var mips = Enumerable.Range(0, mipCount)
            .Select(mip => Math.Max(1, CubeSize >> mip))
            .Select(size => MemoryMarshal.AsBytes(Enumerable.Repeat(texel, size * size).SelectMany(values => values).ToArray().AsSpan()).ToArray())
            .ToList();
        probe.WriteLayers(cube, [.. Enumerable.Repeat<IReadOnlyList<byte[]>>(mips, Faces)]);
        return cube;
    }

    private float Shade(GpuBackend backend, FurnaceSurface surface, float radiance)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        var irradiance = CreateUniformCube(probe, radiance, 1);
        var prefilter = CreateUniformCube(probe, radiance, PrefilterMips);
        var dfg = probe.CreateTexture(new TextureDesc(DfgSize, DfgSize, 1, Format.Rgba16Float, TextureUsage.ShaderResource | TextureUsage.UnorderedAccess));
        var irradianceRead = device.CreateShaderResourceView(irradiance.Handle, new TextureViewDesc(Format.Rgba16Float, 0, 1, TextureViewDimension.Cube, 0, Faces));
        var prefilterRead = device.CreateShaderResourceView(prefilter.Handle, new TextureViewDesc(Format.Rgba16Float, 0, PrefilterMips, TextureViewDimension.Cube, 0, Faces));
        var dfgRead = device.CreateShaderResourceView(dfg.Handle, new TextureViewDesc(Format.Rgba16Float, 0, 1));
        var dfgWrite = device.CreateUnorderedAccessView(dfg.Handle, new TextureViewDesc(Format.Rgba16Float, 0, 1));
        var furnace = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_furnace)), _furnace.Name);

        var lit = new StorageReadback(device).Read((commands, output) =>
        {
            commands.Barrier(
                [],
                [],
                [irradiance.TransitionTo(TextureState.ComputeRead), prefilter.TransitionTo(TextureState.ComputeRead), dfg.TransitionTo(TextureState.ComputeWrite)]);
            commands.SetPipeline(pipelines.Get(_dfg));
            commands.PushConstants(new IblDfgConstants { OutputIndex = dfgWrite.Value, Size = DfgSize });
            commands.Dispatch(ComputeGroups.Count(DfgSize, GroupSize), ComputeGroups.Count(DfgSize, GroupSize), 1);
            commands.Barrier([], [], [dfg.TransitionTo(TextureState.ComputeRead)]);
            commands.SetPipeline(furnace);
            commands.PushConstants(new FurnaceConstants(
                new Vector3(surface.Albedo),
                surface.Metallic,
                surface.Roughness,
                irradianceRead.Value,
                prefilterRead.Value,
                dfgRead.Value,
                output));
            commands.Dispatch(1, 1, 1);
        });

        device.Release(furnace);
        device.Release(irradianceRead);
        device.Release(prefilterRead);
        device.Release(dfgRead);
        device.Release(dfgWrite);
        device.Release(irradiance.Handle);
        device.Release(prefilter.Handle);
        device.Release(dfg.Handle);
        return lit.X;
    }
}
