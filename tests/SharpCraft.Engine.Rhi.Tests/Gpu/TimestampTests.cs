using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class TimestampTests(GpuDeviceFixture fixture)
{
    private const int GroupSize = 64;
    private const int ElementSize = 16;
    private const double NanosecondsPerSecond = 1e9;

    private static readonly ShaderManifestEntry _writeBuffer = new("write_buffer_cs", "WriteBuffer.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CompletedTimestamps_TwoFramesAfterAMeasuredDispatch_ShouldHoldThatFramesTicks(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var count = _faker.Random.Int(1, 4096);
        var size = count * ElementSize;
        var buffer = device.CreateBuffer(new BufferDesc(size, 0, BufferUsage.UnorderedAccess, MemoryKind.DeviceLocal), "Timestamp probe buffer");
        var bufferView = device.CreateUnorderedAccessView(buffer, new BufferViewDesc(BufferViewKind.Raw, 0, size));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_writeBuffer)), _writeBuffer.Name);

        var commands = device.BeginFrame();
        var measuredFrame = commands.FrameNumber;
        commands.WriteTimestamp(0);
        commands.SetPipeline(pipeline);
        commands.PushConstants(new WriteBufferConstants(bufferView.Value, (uint)count, _faker.Random.Float()));
        commands.Dispatch(ComputeGroups.Count(count, GroupSize), 1, 1);
        commands.WriteTimestamp(1);
        device.EndFrame(commands);
        device.EndFrame(device.BeginFrame());
        device.EndFrame(device.BeginFrame());
        var completed = device.CompletedTimestamps;
        device.Release(pipeline);
        device.Release(bufferView);
        device.Release(buffer);

        var ticks = completed.Ticks;
        completed.FrameNumber.Should().Be(measuredFrame);
        ticks.Should().HaveCount(TimestampQueries.Capacity);
        ticks[0].Should().BeGreaterThan(0);
        ticks[1].Should().BeGreaterThanOrEqualTo(ticks[0]);
        ((ticks[1] - ticks[0]) * device.Capabilities.TimestampPeriodNanoseconds).Should().BeLessThan(NanosecondsPerSecond);
        ticks[2].Should().Be(0);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void FrameNumber_OverConsecutiveFrames_ShouldIncreaseByOnePerFrame(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);

        var frameNumbers = new List<ulong>();
        for (var frame = 0; frame < 3; frame++)
        {
            var commands = device.BeginFrame();
            frameNumbers.Add(commands.FrameNumber);
            device.EndFrame(commands);
        }

        frameNumbers.Should().Equal(frameNumbers[0], frameNumbers[0] + 1, frameNumbers[0] + 2);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void WriteTimestamp_WhenIndexIsTheCapacity_ShouldThrowArgumentOutOfRange(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);

        var commands = device.BeginFrame();
        var thrown = Record.Exception(() => commands.WriteTimestamp(TimestampQueries.Capacity));
        device.EndFrame(commands);

        thrown.Should().BeOfType<ArgumentOutOfRangeException>()
            .Which.ActualValue.Should().Be(TimestampQueries.Capacity);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }
}
