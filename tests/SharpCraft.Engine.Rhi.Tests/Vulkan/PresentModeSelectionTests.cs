using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi.Vulkan;
using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Tests.Vulkan;

public class PresentModeSelectionTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Select_WithVSync_ShouldReturnFifo()
    {
        var available = Shuffle(VkPresentModeKHR.Immediate, VkPresentModeKHR.Mailbox, VkPresentModeKHR.Fifo, VkPresentModeKHR.FifoRelaxed);

        var selected = PresentModeSelection.Select(true, available);

        selected.Should().Be(VkPresentModeKHR.Fifo);
    }

    [Fact]
    public void Select_WithoutVSyncAndMailboxOffered_ShouldReturnMailbox()
    {
        var available = Shuffle(VkPresentModeKHR.Immediate, VkPresentModeKHR.Mailbox, VkPresentModeKHR.Fifo, VkPresentModeKHR.FifoRelaxed);

        var selected = PresentModeSelection.Select(false, available);

        selected.Should().Be(VkPresentModeKHR.Mailbox);
    }

    [Fact]
    public void Select_WithoutVSyncAndImmediateButNoMailboxOffered_ShouldReturnImmediate()
    {
        var available = Shuffle(VkPresentModeKHR.Immediate, VkPresentModeKHR.Fifo, VkPresentModeKHR.FifoRelaxed);

        var selected = PresentModeSelection.Select(false, available);

        selected.Should().Be(VkPresentModeKHR.Immediate);
    }

    [Fact]
    public void Select_WithoutVSyncAndNeitherMailboxNorImmediateOffered_ShouldReturnFifo()
    {
        var available = Shuffle(VkPresentModeKHR.Fifo, VkPresentModeKHR.FifoRelaxed);

        var selected = PresentModeSelection.Select(false, available);

        selected.Should().Be(VkPresentModeKHR.Fifo);
    }

    private List<VkPresentModeKHR> Shuffle(params VkPresentModeKHR[] modes) => _faker.Random
        .Shuffle(modes)
        .ToList();
}
