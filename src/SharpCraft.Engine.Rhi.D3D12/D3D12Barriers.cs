using NativeAccess = Vortice.Direct3D12.BarrierAccess;
using NativeLayout = Vortice.Direct3D12.BarrierLayout;
using NativeSync = Vortice.Direct3D12.BarrierSync;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// Maps RHI barrier synchronization, access, and layout onto Direct3D 12 enhanced barriers.
/// </summary>
internal static class D3D12Barriers
{
    private static readonly (BarrierSync Rhi, NativeSync Native)[] _syncs =
    [
        (BarrierSync.IndexInput, NativeSync.IndexInput),
        (BarrierSync.VertexShading, NativeSync.VertexShading),
        (BarrierSync.PixelShading, NativeSync.PixelShading),
        (BarrierSync.DepthStencil, NativeSync.DepthStencil),
        (BarrierSync.RenderTarget, NativeSync.RenderTarget),
        (BarrierSync.ComputeShading, NativeSync.ComputeShading),
        (BarrierSync.Copy, NativeSync.Copy),
        (BarrierSync.ExecuteIndirect, NativeSync.ExecuteIndirect),
        (BarrierSync.All, NativeSync.All)
    ];

    private static readonly (BarrierAccess Rhi, NativeAccess Native)[] _accesses =
    [
        (BarrierAccess.ConstantBuffer, NativeAccess.ConstantBuffer),
        (BarrierAccess.IndexBuffer, NativeAccess.IndexBuffer),
        (BarrierAccess.ShaderResource, NativeAccess.ShaderResource),
        (BarrierAccess.UnorderedAccess, NativeAccess.UnorderedAccess),
        (BarrierAccess.RenderTarget, NativeAccess.RenderTarget),
        (BarrierAccess.DepthStencilRead, NativeAccess.DepthStencilRead),
        (BarrierAccess.DepthStencilWrite, NativeAccess.DepthStencilWrite),
        (BarrierAccess.CopySource, NativeAccess.CopySource),
        (BarrierAccess.CopyDest, NativeAccess.CopyDestination),
        (BarrierAccess.IndirectArgument, NativeAccess.IndirectArgument)
    ];

    /// <summary>
    /// Returns the Direct3D 12 synchronization scope for an RHI one.
    /// </summary>
    public static NativeSync ToNative(BarrierSync sync)
    {
        var native = NativeSync.None;
        foreach (var (rhi, mapped) in _syncs)
        {
            if (sync.HasFlag(rhi))
            {
                native |= mapped;
            }
        }

        return native;
    }

    /// <summary>
    /// Returns the Direct3D 12 access for an RHI one, with <see cref="NativeAccess.NoAccess"/> for none.
    /// </summary>
    public static NativeAccess ToNative(BarrierAccess access)
    {
        if (access == BarrierAccess.NoAccess)
        {
            return NativeAccess.NoAccess;
        }

        var native = NativeAccess.Common;
        foreach (var (rhi, mapped) in _accesses)
        {
            if (access.HasFlag(rhi))
            {
                native |= mapped;
            }
        }

        return native;
    }

    /// <summary>
    /// Returns the Direct3D 12 layout for an RHI texture layout.
    /// </summary>
    public static NativeLayout ToNative(TextureLayout layout) => layout switch
    {
        TextureLayout.Undefined => NativeLayout.Undefined,
        TextureLayout.Present => NativeLayout.Present,
        TextureLayout.RenderTarget => NativeLayout.RenderTarget,
        TextureLayout.DepthStencilWrite => NativeLayout.DepthStencilWrite,
        TextureLayout.DepthStencilRead => NativeLayout.DepthStencilRead,
        TextureLayout.ShaderResource => NativeLayout.ShaderResource,
        TextureLayout.UnorderedAccess => NativeLayout.UnorderedAccess,
        TextureLayout.CopySource => NativeLayout.CopySource,
        TextureLayout.CopyDest => NativeLayout.CopyDestination,
        _ => throw new ArgumentOutOfRangeException(nameof(layout), layout, null)
    };
}
