using DxgiFormat = Vortice.DXGI.Format;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// Maps RHI formats to DXGI formats.
/// </summary>
internal static class D3D12Formats
{
    /// <summary>
    /// Returns the DXGI format for an RHI texel format.
    /// </summary>
    public static DxgiFormat ToDxgi(Format format) => format switch
    {
        Format.Unknown => DxgiFormat.Unknown,
        Format.Rgba8Unorm => DxgiFormat.R8G8B8A8_UNorm,
        Format.Rgba8UnormSrgb => DxgiFormat.R8G8B8A8_UNorm_SRgb,
        Format.Bgra8Unorm => DxgiFormat.B8G8R8A8_UNorm,
        Format.Rgba16Float => DxgiFormat.R16G16B16A16_Float,
        Format.Rgba32Float => DxgiFormat.R32G32B32A32_Float,
        Format.D32Float => DxgiFormat.R32_Float,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
    };

    /// <summary>
    /// Returns the DXGI format for an RHI index width.
    /// </summary>
    public static DxgiFormat ToDxgi(IndexFormat format) => format switch
    {
        IndexFormat.UInt16 => DxgiFormat.R16_UInt,
        IndexFormat.UInt32 => DxgiFormat.R32_UInt,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
    };
}
