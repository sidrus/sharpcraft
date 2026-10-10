using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi.Vulkan;
using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Tests.Vulkan;

public class VulkanBarriersTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void ToVk_WhenTextureBarrierHasNoSourceStages_ShouldWaitForAllEarlierCommands()
    {
        var barrier = new TextureBarrier(
            new TextureHandle(_faker.Random.UInt(), _faker.Random.UInt(1)),
            BarrierSync.None,
            _faker.PickRandom(BarrierSync.RenderTarget, BarrierSync.DepthStencil, BarrierSync.ComputeShading, BarrierSync.Copy),
            BarrierAccess.NoAccess,
            _faker.PickRandom(BarrierAccess.RenderTarget, BarrierAccess.DepthStencilWrite, BarrierAccess.UnorderedAccess, BarrierAccess.CopyDest),
            TextureLayout.Undefined,
            _faker.PickRandom(TextureLayout.RenderTarget, TextureLayout.DepthStencilWrite, TextureLayout.UnorderedAccess, TextureLayout.CopyDest),
            new SubresourceRange(0, _faker.Random.Int(1, 12)),
            true);

        var texture = new TextureDesc(_faker.Random.Int(1, 64), _faker.Random.Int(1, 64), 12, Format.Rgba8Unorm, TextureUsage.RenderTarget);

        var native = VulkanBarriers.ToVk(barrier, new VulkanTexture(VkImage.Null, VmaAllocation.Null, [], texture));

        native.srcStageMask.Should().Be(VkPipelineStageFlags2.AllCommands);
    }
}
