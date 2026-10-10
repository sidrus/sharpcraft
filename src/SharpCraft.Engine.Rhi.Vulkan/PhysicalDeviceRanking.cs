using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// Chooses the physical device a Vulkan device is created on.
/// </summary>
internal static class PhysicalDeviceRanking
{
    private static readonly VkPhysicalDeviceType[] _hardwarePreference =
    [
        VkPhysicalDeviceType.DiscreteGpu,
        VkPhysicalDeviceType.IntegratedGpu,
        VkPhysicalDeviceType.Cpu
    ];

    private static readonly VkPhysicalDeviceType[] _softwarePreference = [VkPhysicalDeviceType.Cpu];

    /// <summary>
    /// Returns the index of the preferred device for the requested adapter kind.
    /// </summary>
    /// <param name="types">The type of each enumerated physical device.</param>
    /// <param name="adapter">The requested adapter kind.</param>
    /// <exception cref="GpuDeviceUnavailableException">No device matches the adapter kind.</exception>
    public static int Select(IReadOnlyList<VkPhysicalDeviceType> types, GpuAdapterKind adapter)
    {
        var preference = adapter == GpuAdapterKind.Software ? _softwarePreference : _hardwarePreference;
        foreach (var wanted in preference)
        {
            for (var index = 0; index < types.Count; index++)
            {
                if (types[index] == wanted)
                {
                    return index;
                }
            }
        }

        throw new GpuDeviceUnavailableException(GpuDeviceUnavailableReason.NoAdapter, []);
    }
}
