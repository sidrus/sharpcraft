using AwesomeAssertions;
using Bogus;
using Microsoft.Extensions.Logging.Abstractions;
using SharpCraft.Engine.Rhi.D3D12;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class D3D12ValidationRoutingTests
{
    private static readonly GpuDeviceOptions _options = new(GpuAdapterKind.Hardware, true, null);

    private readonly Faker _faker = new();

    [Fact]
    public void Diagnostics_WhenALaterDeviceRegisteredItsCallback_ShouldCountTheErrorOnTheDeviceThatReportedIt()
    {
        using var first = D3D12Device.Create(_options, NullLoggerFactory.Instance);
        using var second = D3D12Device.Create(_options, NullLoggerFactory.Instance);
        using var native = first.Queue.GetDevice<ID3D12Device>();
        using var infoQueue = native.QueryInterface<ID3D12InfoQueue>();

        infoQueue.AddApplicationMessage(MessageSeverity.Error, _faker.Lorem.Sentence());

        (first.Diagnostics.ValidationErrorCount, second.Diagnostics.ValidationErrorCount).Should().Be((1, 0));
    }
}
