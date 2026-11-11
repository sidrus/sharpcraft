using Vortice.Direct3D12;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// The fixed sampler heap entries, indexed by <see cref="SamplerSlot"/>.
/// </summary>
internal static class D3D12Samplers
{
    private const uint MaxAnisotropy = 16;

    /// <summary>
    /// Returns the sampler description for a fixed slot.
    /// </summary>
    public static SamplerDescription Describe(SamplerSlot slot) => slot switch
    {
        SamplerSlot.PointClamp => Create(Filter.MinMagMipPoint, TextureAddressMode.Clamp),
        SamplerSlot.LinearClamp => Create(Filter.MinMagLinearMipPoint, TextureAddressMode.Clamp),
        SamplerSlot.LinearWrap => Create(Filter.MinMagLinearMipPoint, TextureAddressMode.Wrap),
        SamplerSlot.AnisotropicWrap => Create(Filter.Anisotropic, TextureAddressMode.Wrap) with { MaxAnisotropy = MaxAnisotropy },
        SamplerSlot.ShadowCompare => Create(Filter.ComparisonMinMagLinearMipPoint, TextureAddressMode.Clamp) with { ComparisonFunction = ComparisonFunction.Greater },
        SamplerSlot.TrilinearClamp => Create(Filter.MinMagMipLinear, TextureAddressMode.Clamp),
        SamplerSlot.AnisotropicWrapClampV => Create(Filter.Anisotropic, TextureAddressMode.Wrap) with
        {
            AddressV = TextureAddressMode.Clamp,
            MaxAnisotropy = MaxAnisotropy
        },
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
    };

    private static SamplerDescription Create(Filter filter, TextureAddressMode address) =>
        new(filter, address, address, address, 0f, 1, ComparisonFunction.Never, 0f, float.MaxValue);
}
