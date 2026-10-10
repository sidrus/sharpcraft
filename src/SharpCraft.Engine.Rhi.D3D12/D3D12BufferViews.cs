using Vortice.Direct3D12;
using DxgiFormat = Vortice.DXGI.Format;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// Describes structured and raw buffer views in the resource heap.
/// </summary>
internal static class D3D12BufferViews
{
    private const int RawElementSize = 4;

    /// <summary>
    /// Describes a read-only view, which shaders load as a <c>StructuredBuffer</c> or a <c>ByteAddressBuffer</c>.
    /// </summary>
    public static ShaderResourceViewDescription DescribeShaderResource(BufferDesc buffer, BufferViewDesc view)
    {
        var (format, stride) = DescribeElements(buffer, view);
        return new ShaderResourceViewDescription
        {
            Format = format,
            ViewDimension = ShaderResourceViewDimension.Buffer,
            Shader4ComponentMapping = ShaderComponentMapping.Default,
            Buffer = new BufferShaderResourceView
            {
                FirstElement = (ulong)(view.Offset / stride),
                NumElements = (uint)(view.Size / stride),
                StructureByteStride = view.Kind == BufferViewKind.Structured ? (uint)stride : 0,
                Flags = view.Kind == BufferViewKind.Raw ? BufferShaderResourceViewFlags.Raw : BufferShaderResourceViewFlags.None
            }
        };
    }

    /// <summary>
    /// Describes a read-write view, which shaders load as a <c>RWStructuredBuffer</c> or a <c>RWByteAddressBuffer</c>.
    /// </summary>
    public static UnorderedAccessViewDescription DescribeUnorderedAccess(BufferDesc buffer, BufferViewDesc view)
    {
        var (format, stride) = DescribeElements(buffer, view);
        return new UnorderedAccessViewDescription
        {
            Format = format,
            ViewDimension = UnorderedAccessViewDimension.Buffer,
            Buffer = new BufferUnorderedAccessView
            {
                FirstElement = (ulong)(view.Offset / stride),
                NumElements = (uint)(view.Size / stride),
                StructureByteStride = view.Kind == BufferViewKind.Structured ? (uint)stride : 0,
                Flags = view.Kind == BufferViewKind.Raw ? BufferUnorderedAccessViewFlags.Raw : BufferUnorderedAccessViewFlags.None
            }
        };
    }

    private static (DxgiFormat Format, int Stride) DescribeElements(BufferDesc buffer, BufferViewDesc view) => view.Kind switch
    {
        BufferViewKind.Raw => (DxgiFormat.R32_Typeless, RawElementSize),
        BufferViewKind.Structured when buffer.Stride > 0 => (DxgiFormat.Unknown, buffer.Stride),
        BufferViewKind.Structured => throw new ArgumentException("A structured view needs a buffer created with a non-zero stride.", nameof(buffer)),
        _ => throw new ArgumentOutOfRangeException(nameof(view), view.Kind, null)
    };
}
