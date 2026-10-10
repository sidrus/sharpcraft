using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class BufferViewTests(GpuDeviceFixture fixture)
{
    private const float Tolerance = 1e-6f;
    private const int GroupSize = 64;
    private const int ElementSize = 16;

    private static readonly BufferUsage _readWriteUsage = BufferUsage.ShaderResource | BufferUsage.UnorderedAccess | BufferUsage.CopySource | BufferUsage.CopyDest;
    private static readonly ShaderManifestEntry _readBuffer = new("read_buffer_cs", "ReadBuffer.hlsl", "CSMain", ShaderStage.Compute, []);
    private static readonly ShaderManifestEntry _writeBuffer = new("write_buffer_cs", "WriteBuffer.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CreateShaderResourceView_OnUnorderedAccessBuffer_ShouldReadTheBufferContents(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var count = _faker.Random.Int(1, 200);
        var values = Enumerable.Range(0, count)
            .Select(_ => new Vector4(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float()))
            .ToArray();
        var size = count * ElementSize;
        var buffer = device.CreateBuffer(new BufferDesc(size, 0, _readWriteUsage, MemoryKind.DeviceLocal), "Probe buffer");
        var output = probe.CreateTexture(new TextureDesc(count, 1, 1, Format.Rgba32Float, TextureUsage.UnorderedAccess | TextureUsage.CopySource));
        var bufferView = device.CreateShaderResourceView(buffer, new BufferViewDesc(BufferViewKind.Raw, 0, size));
        var outputView = device.CreateUnorderedAccessView(output.Handle, new TextureViewDesc(Format.Rgba32Float, 0, 1));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_readBuffer)), _readBuffer.Name);

        var commands = device.BeginFrame();
        var upload = device.AllocateUpload(size, ElementSize);
        MemoryMarshal.AsBytes(values.AsSpan()).CopyTo(upload.Span);
        commands.CopyBuffer(upload.Buffer, upload.Offset, buffer, 0, size);
        commands.Barrier(
            [],
            [new BufferBarrier(buffer, BarrierSync.Copy, BarrierSync.ComputeShading, BarrierAccess.CopyDest, BarrierAccess.ShaderResource)],
            [output.TransitionTo(TextureState.ComputeWrite)]);
        commands.SetPipeline(pipeline);
        commands.PushConstants(new ReadBufferConstants(bufferView.Value, outputView.Value, (uint)count));
        commands.Dispatch(ComputeGroups.Count(count, GroupSize), 1, 1);
        device.EndFrame(commands);
        var texels = probe.ReadTexture(output, new TextureRegion(0, 0, 0, count, 1));
        device.Release(bufferView);
        device.Release(outputView);
        device.Release(buffer);
        device.Release(output.Handle);

        texels.ShouldBeApproximately(values, Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CreateUnorderedAccessView_OnUnorderedAccessBuffer_ShouldStoreTheShaderWrites(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var count = _faker.Random.Int(1, 200);
        var seed = _faker.Random.Float(-100, 100);
        var size = count * ElementSize;
        var buffer = device.CreateBuffer(new BufferDesc(size, 0, _readWriteUsage, MemoryKind.DeviceLocal), "Probe buffer");
        var readback = device.CreateBuffer(new BufferDesc(size, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Probe readback");
        var bufferView = device.CreateUnorderedAccessView(buffer, new BufferViewDesc(BufferViewKind.Raw, 0, size));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_writeBuffer)), _writeBuffer.Name);

        var commands = device.BeginFrame();
        commands.SetPipeline(pipeline);
        commands.PushConstants(new WriteBufferConstants(bufferView.Value, (uint)count, seed));
        commands.Dispatch(ComputeGroups.Count(count, GroupSize), 1, 1);
        commands.Barrier(
            [],
            [new BufferBarrier(buffer, BarrierSync.ComputeShading, BarrierSync.Copy, BarrierAccess.UnorderedAccess, BarrierAccess.CopySource)],
            []);
        commands.CopyBuffer(buffer, 0, readback, 0, size);
        device.EndFrame(commands);
        device.WaitIdle();
        var stored = MemoryMarshal.Cast<byte, Vector4>(device.MapBuffer(readback)).ToArray();
        device.Release(bufferView);
        device.Release(buffer);
        device.Release(readback);

        var expected = Enumerable.Range(0, count)
            .Select(index => new Vector4(index, index * 2f, seed, seed + index))
            .ToList();
        stored.ShouldBeApproximately(expected, Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }
}
