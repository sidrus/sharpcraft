using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class PushConstantsTests(GpuDeviceFixture fixture)
{
    private const int ValueSize = sizeof(uint);

    private static readonly ShaderManifestEntry _storeConstant = new("store_constant_cs", "StoreConstant.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void PushConstants_WhenTheSizeIsNotWholeDwords_ShouldZeroThePaddingOfTheLastDword(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var value = _faker.Random.Byte();
        var buffer = device.CreateBuffer(new BufferDesc(ValueSize, 0, BufferUsage.UnorderedAccess | BufferUsage.CopySource, MemoryKind.DeviceLocal), "Probe buffer");
        var readback = device.CreateBuffer(new BufferDesc(ValueSize, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Probe readback");
        var bufferView = device.CreateUnorderedAccessView(buffer, new BufferViewDesc(BufferViewKind.Raw, 0, ValueSize));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_storeConstant)), _storeConstant.Name);

        var commands = device.BeginFrame();
        commands.SetPipeline(pipeline);
        commands.PushConstants(new StoreConstantConstants(bufferView.Value, uint.MaxValue));
        commands.PushConstants(new PackedStoreConstantConstants(bufferView.Value, value));
        commands.Dispatch(1, 1, 1);
        commands.Barrier(
            [],
            [new BufferBarrier(buffer, BarrierSync.ComputeShading, BarrierSync.Copy, BarrierAccess.UnorderedAccess, BarrierAccess.CopySource)],
            []);
        commands.CopyBuffer(buffer, 0, readback, 0, ValueSize);
        device.EndFrame(commands);
        device.WaitIdle();
        var stored = BitConverter.ToUInt32(device.MapBuffer(readback));
        device.Release(bufferView);
        device.Release(buffer);
        device.Release(readback);

        stored.Should().Be(value);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }
}
