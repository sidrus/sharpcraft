using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class CubeTextureTests(GpuDeviceFixture fixture)
{
    private const int Faces = TextureDescValidator.CubeFaces;
    private const int MipLevels = 2;
    private const int WrittenMip = 1;
    private const int CopiedFace = 4;
    private const int GroupSize = 8;
    private const float Tolerance = 1e-3f;

    private static readonly ShaderManifestEntry _writeFaces = new("write_cube_faces_cs", "WriteCubeFaces.hlsl", "CSMain", ShaderStage.Compute, []);
    private static readonly ShaderManifestEntry _sampleCube = new("sample_cube_cs", "SampleCube.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CreateShaderResourceView_WhenACubeViewSamplesAlongEachAxis_ShouldReturnThatFacesIndex(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var cube = CreateCube(probe);
        var view = device.CreateShaderResourceView(cube.Handle, new TextureViewDesc(Format.Rgba16Float, 0, MipLevels, TextureViewDimension.Cube, 0, Faces));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_sampleCube)), _sampleCube.Name);

        var samples = new StorageBufferReadback(device).Read(Faces, (commands, output) =>
        {
            commands.Barrier([], [], [cube.TransitionTo(TextureState.ComputeRead)]);
            commands.SetPipeline(pipeline);
            commands.PushConstants(new SampleCubeConstants(view.Value, output.Value, WrittenMip));
            commands.Dispatch(1, 1, 1);
        });
        device.Release(pipeline);
        device.Release(view);
        device.Release(cube.Handle);

        var expected = Enumerable.Range(0, Faces)
            .Select(face => new Vector4(face, 0f, 0f, 1f))
            .ToList();
        samples.ShouldBeApproximately(expected, Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CopyTextureToBuffer_WhenTheRegionNamesOneFaceAndMip_ShouldReadThatFace(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var cube = CreateCube(probe);
        var mipSize = Math.Max(1, cube.Desc.Width >> WrittenMip);

        var texels = probe.ReadTexture(cube, new TextureRegion(WrittenMip, 0, 0, mipSize, mipSize, CopiedFace));
        device.Release(cube.Handle);

        texels.ShouldBeApproximately(Enumerable.Repeat(new Vector4(CopiedFace, 0f, 0f, 1f), mipSize * mipSize).ToList(), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private ProbeTexture CreateCube(GpuProbe probe)
    {
        var device = probe.Device;
        var size = _faker.Random.Int(2, 32);
        var mipSize = Math.Max(1, size >> WrittenMip);
        var cube = probe.CreateTexture(new TextureDesc(
            size,
            size,
            MipLevels,
            Format.Rgba16Float,
            TextureUsage.ShaderResource | TextureUsage.UnorderedAccess | TextureUsage.CopySource,
            TextureDimension.Cube,
            Faces));
        var output = device.CreateUnorderedAccessView(cube.Handle, new TextureViewDesc(Format.Rgba16Float, WrittenMip, 1, TextureViewDimension.Texture2DArray, 0, Faces));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_writeFaces)), _writeFaces.Name);

        var commands = device.BeginFrame();
        commands.Barrier([], [], [cube.TransitionTo(TextureState.ComputeWrite)]);
        commands.SetPipeline(pipeline);
        commands.PushConstants(new WriteCubeFacesConstants(output.Value, (uint)mipSize));
        commands.Dispatch(ComputeGroups.Count(mipSize, GroupSize), ComputeGroups.Count(mipSize, GroupSize), Faces);
        device.EndFrame(commands);
        device.Release(pipeline);
        device.Release(output);
        return cube;
    }
}
