using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class CubeConventionTests(GpuDeviceFixture fixture)
{
    private const int Faces = TextureDescValidator.CubeFaces;
    private const int GroupSize = 8;
    private const int TexelsPerFace = 16;
    private const float Tolerance = 1e-3f;

    private static readonly ShaderManifestEntry _write = new("cube_convention_write_cs", "CubeConvention.hlsl", "CSWrite", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CubeDirection_WhenTheCubeIsSampledAtATexelsDirection_ShouldReturnThatTexelsDirection(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var size = _faker.Random.Int(4, 16);
        var cube = probe.CreateTexture(new TextureDesc(
            size,
            size,
            1,
            Format.Rgba16Float,
            TextureUsage.ShaderResource | TextureUsage.UnorderedAccess | TextureUsage.CopySource,
            TextureDimension.Cube,
            Faces));
        var cubeRead = device.CreateShaderResourceView(cube.Handle, new TextureViewDesc(Format.Rgba16Float, 0, 1, TextureViewDimension.Cube, 0, Faces));
        WriteDirections(probe, cube, size);

        var sampled = new CubeTexelReader(device).Read(cubeRead, size);
        var written = Enumerable.Range(0, Faces)
            .Select(face => probe.ReadTexture(cube, new TextureRegion(0, 0, 0, size, size, face)))
            .ToList();
        device.Release(cubeRead);
        device.Release(cube.Handle);

        for (var face = 0; face < Faces; face++)
        {
            var texels = Enumerable.Range(0, TexelsPerFace)
                .Select(_ => _faker.Random.Int(0, (size * size) - 1))
                .ToList();
            texels.Select(texel => sampled[face][texel]).ToList().ShouldBeApproximately(texels.Select(texel => written[face][texel]).ToList(), Tolerance);
        }

        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static void WriteDirections(GpuProbe probe, ProbeTexture cube, int size)
    {
        var device = probe.Device;
        var output = device.CreateUnorderedAccessView(cube.Handle, new TextureViewDesc(Format.Rgba16Float, 0, 1, TextureViewDimension.Texture2DArray, 0, Faces));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_write)), _write.Name);

        var commands = device.BeginFrame();
        commands.Barrier([], [], [cube.TransitionTo(TextureState.ComputeWrite)]);
        commands.SetPipeline(pipeline);
        commands.PushConstants(new CubeConventionConstants(0, output.Value, (uint)size));
        commands.Dispatch(ComputeGroups.Count(size, GroupSize), ComputeGroups.Count(size, GroupSize), Faces);
        commands.Barrier([], [], [cube.TransitionTo(TextureState.ComputeRead)]);
        device.EndFrame(commands);
        device.Release(pipeline);
        device.Release(output);
    }
}
