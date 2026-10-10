using Vortice.Direct3D12;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// The one root signature every graphics and compute pipeline shares.
/// </summary>
internal static class D3D12RootSignature
{
    /// <summary>
    /// The root parameter holding the pass constants at <c>b0, space0</c>.
    /// </summary>
    public const uint PassConstantsParameter = 0;

    /// <summary>
    /// The root parameter holding the constant buffer address at <c>b1, space0</c>.
    /// </summary>
    public const uint ConstantBufferParameter = 1;

    /// <summary>
    /// The number of 32-bit pass constants.
    /// </summary>
    public const int PassConstantDwords = 16;

    /// <summary>
    /// Creates the global root signature on a device.
    /// </summary>
    public static ID3D12RootSignature Create(ID3D12Device device)
    {
        RootParameter1[] parameters =
        [
            new(new RootConstants(0, 0, PassConstantDwords), ShaderVisibility.All),
            new(RootParameterType.ConstantBufferView, new RootDescriptor1(1, 0, RootDescriptorFlags.DataStaticWhileSetAtExecute), ShaderVisibility.All)
        ];
        var description = new RootSignatureDescription1(
            RootSignatureFlags.ConstantBufferViewShaderResourceViewUnorderedAccessViewHeapDirectlyIndexed | RootSignatureFlags.SamplerHeapDirectlyIndexed,
            parameters,
            []);
        return device.CreateRootSignature(description);
    }
}
