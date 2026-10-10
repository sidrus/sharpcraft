using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi.Vulkan;
using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Tests.Vulkan;

public class PhysicalDeviceRankingTests
{
    private static readonly VkPhysicalDeviceType[] _belowDiscrete =
    [
        VkPhysicalDeviceType.IntegratedGpu,
        VkPhysicalDeviceType.Cpu,
        VkPhysicalDeviceType.VirtualGpu,
        VkPhysicalDeviceType.Other
    ];

    private static readonly VkPhysicalDeviceType[] _belowIntegrated =
    [
        VkPhysicalDeviceType.Cpu,
        VkPhysicalDeviceType.VirtualGpu,
        VkPhysicalDeviceType.Other
    ];

    private static readonly VkPhysicalDeviceType[] _unranked =
    [
        VkPhysicalDeviceType.VirtualGpu,
        VkPhysicalDeviceType.Other
    ];

    private static readonly VkPhysicalDeviceType[] _gpus =
    [
        VkPhysicalDeviceType.DiscreteGpu,
        VkPhysicalDeviceType.IntegratedGpu,
        VkPhysicalDeviceType.VirtualGpu,
        VkPhysicalDeviceType.Other
    ];

    private readonly Faker _faker = new();

    [Fact]
    public void Select_HardwareWithDiscreteDevice_ShouldReturnFirstDiscreteIndex()
    {
        var (types, expected) = CreateTypesWithFirst(VkPhysicalDeviceType.DiscreteGpu, _belowDiscrete);

        var selected = PhysicalDeviceRanking.Select(types, GpuAdapterKind.Hardware);

        selected.Should().Be(expected);
    }

    [Fact]
    public void Select_HardwareWithIntegratedButNoDiscreteDevice_ShouldReturnFirstIntegratedIndex()
    {
        var (types, expected) = CreateTypesWithFirst(VkPhysicalDeviceType.IntegratedGpu, _belowIntegrated);

        var selected = PhysicalDeviceRanking.Select(types, GpuAdapterKind.Hardware);

        selected.Should().Be(expected);
    }

    [Fact]
    public void Select_HardwareWithOnlyCpuDevices_ShouldReturnFirstCpuIndex()
    {
        var (types, expected) = CreateTypesWithFirst(VkPhysicalDeviceType.Cpu, _unranked);

        var selected = PhysicalDeviceRanking.Select(types, GpuAdapterKind.Hardware);

        selected.Should().Be(expected);
    }

    [Fact]
    public void Select_SoftwareWithCpuDevice_ShouldReturnFirstCpuIndex()
    {
        var (types, expected) = CreateTypesWithFirst(VkPhysicalDeviceType.Cpu, _gpus);

        var selected = PhysicalDeviceRanking.Select(types, GpuAdapterKind.Software);

        selected.Should().Be(expected);
    }

    [Theory]
    [InlineData(GpuAdapterKind.Hardware, new[] { VkPhysicalDeviceType.VirtualGpu, VkPhysicalDeviceType.Other })]
    [InlineData(GpuAdapterKind.Hardware, new VkPhysicalDeviceType[0])]
    [InlineData(GpuAdapterKind.Software, new[] { VkPhysicalDeviceType.DiscreteGpu, VkPhysicalDeviceType.IntegratedGpu, VkPhysicalDeviceType.Other })]
    [InlineData(GpuAdapterKind.Software, new VkPhysicalDeviceType[0])]
    public void Select_WhenNoDeviceMatches_ShouldThrowNoAdapter(GpuAdapterKind adapter, VkPhysicalDeviceType[] types)
    {
        var select = () => PhysicalDeviceRanking.Select(types, adapter);

        select.Should().Throw<GpuDeviceUnavailableException>().Which.Reason.Should().Be(GpuDeviceUnavailableReason.NoAdapter);
    }

    private (List<VkPhysicalDeviceType> Types, int FirstIndex) CreateTypesWithFirst(VkPhysicalDeviceType target, VkPhysicalDeviceType[] filler)
    {
        var types = Enumerable
            .Range(0, _faker.Random.Int(0, 4))
            .Select(_ => _faker.PickRandom(filler))
            .ToList();
        var firstIndex = _faker.Random.Int(0, types.Count);
        types.Insert(firstIndex, target);
        types.Add(target);
        return (types, firstIndex);
    }
}
