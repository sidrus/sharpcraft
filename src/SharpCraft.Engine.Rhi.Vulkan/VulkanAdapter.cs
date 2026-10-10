using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// A physical device and the capability checks the RHI requires of it.
/// </summary>
internal sealed unsafe class VulkanAdapter
{
    /// <summary>
    /// The swapchain extension name.
    /// </summary>
    public const string SwapchainExtension = "VK_KHR_swapchain";

    /// <summary>
    /// The mutable descriptor type extension name.
    /// </summary>
    public const string MutableDescriptorExtension = "VK_EXT_mutable_descriptor_type";

    private const VkQueueFlags RequiredQueueFlags = VkQueueFlags.Graphics | VkQueueFlags.Compute;

    private readonly VkInstanceApi _api;
    private readonly HashSet<string> _extensions;
    private readonly VkQueueFamilyProperties[] _families;

    /// <summary>
    /// Reads the properties and extensions of a physical device.
    /// </summary>
    /// <param name="api">The instance functions.</param>
    /// <param name="handle">The physical device.</param>
    public VulkanAdapter(VkInstanceApi api, VkPhysicalDevice handle)
    {
        _api = api;
        Handle = handle;
        api.vkGetPhysicalDeviceProperties(handle, out var properties);
        Properties = properties;
        Name = NullTerminatedUtf8.Decode(properties.deviceName);
        _extensions = ReadExtensions(api, handle);
        _families = ReadQueueFamilies(api, handle);
    }

    /// <summary>
    /// The physical device.
    /// </summary>
    public VkPhysicalDevice Handle { get; }

    /// <summary>
    /// The device properties and limits.
    /// </summary>
    public VkPhysicalDeviceProperties Properties { get; }

    /// <summary>
    /// The device name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Returns every required capability the device lacks for presenting to a surface, or for headless use when the surface is null.
    /// </summary>
    /// <param name="surface">The presentation surface, or a null handle for a headless device.</param>
    public IReadOnlyList<string> FindMissingCapabilities(VkSurfaceKHR surface)
    {
        var missing = new List<string>();
        if (Properties.apiVersion < VkVersion.Version_1_3)
        {
            missing.Add("Vulkan 1.3");
        }

        var hasMutable = _extensions.Contains(MutableDescriptorExtension);
        var mutable = new VkPhysicalDeviceMutableDescriptorTypeFeaturesEXT();
        var vulkan13 = new VkPhysicalDeviceVulkan13Features { pNext = hasMutable ? &mutable : null };
        var vulkan12 = new VkPhysicalDeviceVulkan12Features { pNext = &vulkan13 };
        var features = new VkPhysicalDeviceFeatures2 { pNext = &vulkan12 };
        _api.vkGetPhysicalDeviceFeatures2(Handle, &features);

        (bool Supported, string Name)[] checks =
        [
            (vulkan13.dynamicRendering, "dynamicRendering"),
            (vulkan13.synchronization2, "synchronization2"),
            (vulkan12.timelineSemaphore, "timelineSemaphore"),
            (vulkan12.scalarBlockLayout, "scalarBlockLayout"),
            (vulkan12.runtimeDescriptorArray, "runtimeDescriptorArray"),
            (vulkan12.descriptorBindingPartiallyBound, "descriptorBindingPartiallyBound"),
            (vulkan12.descriptorBindingSampledImageUpdateAfterBind, "descriptorBindingSampledImageUpdateAfterBind"),
            (vulkan12.descriptorBindingStorageImageUpdateAfterBind, "descriptorBindingStorageImageUpdateAfterBind"),
            (vulkan12.descriptorBindingStorageBufferUpdateAfterBind, "descriptorBindingStorageBufferUpdateAfterBind"),
            (vulkan12.shaderSampledImageArrayNonUniformIndexing, "shaderSampledImageArrayNonUniformIndexing"),
            (vulkan12.shaderStorageImageArrayNonUniformIndexing, "shaderStorageImageArrayNonUniformIndexing"),
            (vulkan12.shaderStorageBufferArrayNonUniformIndexing, "shaderStorageBufferArrayNonUniformIndexing"),
            (features.features.samplerAnisotropy, "samplerAnisotropy"),
            (features.features.depthClamp, "depthClamp"),
            (features.features.shaderStorageImageReadWithoutFormat, "shaderStorageImageReadWithoutFormat"),
            (features.features.shaderStorageImageWriteWithoutFormat, "shaderStorageImageWriteWithoutFormat"),
            (hasMutable, MutableDescriptorExtension),
            (mutable.mutableDescriptorType, "mutableDescriptorType")
        ];
        missing.AddRange(checks
            .Where(check => !check.Supported)
            .Select(check => check.Name));

        if (surface.IsNotNull && !_extensions.Contains(SwapchainExtension))
        {
            missing.Add(SwapchainExtension);
        }

        var family = FindQueueFamily(surface);
        if (family is null)
        {
            missing.Add(surface.IsNotNull ? "graphics and compute queue that can present" : "graphics and compute queue");
        }
        else if (GetTimestampValidBits(family.Value) == 0)
        {
            missing.Add("timestampValidBits");
        }

        return missing;
    }

    /// <summary>
    /// Returns the first queue family with graphics and compute that can present to the surface, or null when none exists.
    /// </summary>
    /// <param name="surface">The presentation surface, or a null handle for a headless device.</param>
    public uint? FindQueueFamily(VkSurfaceKHR surface)
    {
        for (uint index = 0; index < _families.Length; index++)
        {
            if ((_families[index].queueFlags & RequiredQueueFlags) == RequiredQueueFlags && CanPresent(index, surface))
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns how many low bits of a timestamp the queue family writes, 0 when it does not support timestamps.
    /// </summary>
    /// <param name="family">The queue family index.</param>
    public int GetTimestampValidBits(uint family) => (int)_families[family].timestampValidBits;

    private bool CanPresent(uint family, VkSurfaceKHR surface)
    {
        if (surface.IsNull)
        {
            return true;
        }

        _api.vkGetPhysicalDeviceSurfaceSupportKHR(Handle, family, surface, out VkBool32 supported).Check();
        return supported;
    }

    private static VkQueueFamilyProperties[] ReadQueueFamilies(VkInstanceApi api, VkPhysicalDevice handle)
    {
        uint count = 0;
        api.vkGetPhysicalDeviceQueueFamilyProperties(handle, &count, null);
        var families = new VkQueueFamilyProperties[count];
        fixed (VkQueueFamilyProperties* familiesPointer = families)
        {
            api.vkGetPhysicalDeviceQueueFamilyProperties(handle, &count, familiesPointer);
        }

        return families;
    }

    private static HashSet<string> ReadExtensions(VkInstanceApi api, VkPhysicalDevice handle)
    {
        uint count = 0;
        api.vkEnumerateDeviceExtensionProperties(handle, null, &count, null).Check();
        var properties = new VkExtensionProperties[count];
        fixed (VkExtensionProperties* propertiesPointer = properties)
        {
            api.vkEnumerateDeviceExtensionProperties(handle, null, &count, propertiesPointer).Check();
        }

        return properties
            .Select(property => NullTerminatedUtf8.Decode(property.extensionName))
            .ToHashSet();
    }
}
