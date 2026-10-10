using Vortice.Direct3D12;
using Vortice.DXGI;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// The native objects a device is created from.
/// </summary>
/// <param name="Factory">The DXGI factory that enumerated the adapter and creates swapchains.</param>
/// <param name="Adapter">The selected adapter.</param>
/// <param name="Device">The native device.</param>
/// <param name="Options">The options the device was created with.</param>
internal sealed record D3D12NativeDevice(IDXGIFactory6 Factory, IDXGIAdapter1 Adapter, ID3D12Device10 Device, GpuDeviceOptions Options) : IDisposable
{
    /// <inheritdoc />
    public void Dispose()
    {
        Device.Dispose();
        Adapter.Dispose();
        Factory.Dispose();
    }
}
