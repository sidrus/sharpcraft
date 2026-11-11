using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// The fixed sampler heap entries, in <see cref="SamplerSlot"/> order.
/// </summary>
internal static class VulkanSamplerTable
{
    private const float MaxLod = 1000f;
    private const float BlockAnisotropy = 16f;

    /// <summary>
    /// Returns one sampler description per <see cref="SamplerSlot"/>, indexed by the slot value.
    /// </summary>
    /// <param name="maxAnisotropy">The device's highest supported anisotropy.</param>
    public static VkSamplerCreateInfo[] CreateDescriptions(float maxAnisotropy)
    {
        var pointClamp = DescribeLinear(VkSamplerMipmapMode.Nearest, VkSamplerAddressMode.ClampToEdge);
        pointClamp.magFilter = VkFilter.Nearest;
        pointClamp.minFilter = VkFilter.Nearest;

        var anisotropicWrap = DescribeLinear(VkSamplerMipmapMode.Linear, VkSamplerAddressMode.Repeat);
        anisotropicWrap.anisotropyEnable = true;
        anisotropicWrap.maxAnisotropy = Math.Min(BlockAnisotropy, maxAnisotropy);

        var anisotropicWrapClampV = anisotropicWrap;
        anisotropicWrapClampV.addressModeV = VkSamplerAddressMode.ClampToEdge;

        var shadowCompare = DescribeLinear(VkSamplerMipmapMode.Nearest, VkSamplerAddressMode.ClampToEdge);
        shadowCompare.compareEnable = true;
        shadowCompare.compareOp = VkCompareOp.Greater;

        return
        [
            pointClamp,
            DescribeLinear(VkSamplerMipmapMode.Nearest, VkSamplerAddressMode.ClampToEdge),
            DescribeLinear(VkSamplerMipmapMode.Nearest, VkSamplerAddressMode.Repeat),
            anisotropicWrap,
            shadowCompare,
            DescribeLinear(VkSamplerMipmapMode.Linear, VkSamplerAddressMode.ClampToEdge),
            anisotropicWrapClampV
        ];
    }

    private static VkSamplerCreateInfo DescribeLinear(VkSamplerMipmapMode mipmapMode, VkSamplerAddressMode addressMode) => new()
    {
        magFilter = VkFilter.Linear,
        minFilter = VkFilter.Linear,
        mipmapMode = mipmapMode,
        addressModeU = addressMode,
        addressModeV = addressMode,
        addressModeW = addressMode,
        minLod = 0f,
        maxLod = MaxLod
    };
}
