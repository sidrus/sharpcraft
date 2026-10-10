using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class ReleaseQueueGpuTests(GpuDeviceFixture fixture)
{
    private static readonly TextureViewDesc _view = new(Format.Rgba8Unorm, 0, 1);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Release_WhenTheViewsFrameIsInFlight_ShouldReserveItsIndexUntilTheFencePasses(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var texture = device.CreateTexture(new TextureDesc(_faker.Random.Int(1, 64), _faker.Random.Int(1, 64), 1, Format.Rgba8Unorm, TextureUsage.ShaderResource), "Released view texture");

        var commands = device.BeginFrame();
        var released = device.CreateShaderResourceView(texture, _view);
        device.Release(released);
        device.EndFrame(commands);
        var whileInFlight = device.CreateShaderResourceView(texture, _view);
        device.WaitIdle();
        commands = device.BeginFrame();
        var afterFence = device.CreateShaderResourceView(texture, _view);
        device.EndFrame(commands);
        device.Release(whileInFlight);
        device.Release(afterFence);
        device.Release(texture);

        whileInFlight.Should().NotBe(released);
        afterFence.Should().Be(released);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }
}
