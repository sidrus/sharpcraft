using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class MatrixOrderTests(GpuDeviceFixture fixture)
{
    private const float Tolerance = 1e-4f;
    private const int ConstantBufferAlignment = 256;

    private static readonly ShaderManifestEntry _matrixOrder = new("matrix_order_cs", "MatrixOrder.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Mul_WhenTheViewProjectionIsUploadedAsFrameConstants_ShouldMatchVectorTransform(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var matrix = CreateMatrix();
        var vector = new Vector3(_faker.Random.Float(-1f, 1f), _faker.Random.Float(-1f, 1f), _faker.Random.Float(-1f, 1f));
        var frame = new FrameConstants { ViewProjection = matrix };
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_matrixOrder)), _matrixOrder.Name);

        var transformed = new StorageReadback(device).Read((commands, output) =>
        {
            var constants = device.AllocateUpload(Marshal.SizeOf<FrameConstants>(), ConstantBufferAlignment);
            MemoryMarshal.Write(constants.Span, in frame);
            commands.SetPipeline(pipeline);
            commands.SetConstantBuffer(constants);
            commands.PushConstants(new MatrixOrderConstants(vector, output));
            commands.Dispatch(1, 1, 1);
        });
        device.Release(pipeline);

        new[] { transformed }.ShouldBeApproximately([Vector4.Transform(new Vector4(vector, 1f), matrix)], Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private Matrix4x4 CreateMatrix()
    {
        var values = _faker.Make(16, () => _faker.Random.Float(-1f, 1f));
        return new Matrix4x4(
            values[0],
            values[1],
            values[2],
            values[3],
            values[4],
            values[5],
            values[6],
            values[7],
            values[8],
            values[9],
            values[10],
            values[11],
            values[12],
            values[13],
            values[14],
            values[15]);
    }
}
