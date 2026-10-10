using Vortice.Direct3D12;
using Vortice.DXGI;
using DxgiFormat = Vortice.DXGI.Format;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// A flip-discard DXGI swapchain over the device's window, with its back buffers registered as textures.
/// </summary>
internal sealed class D3D12Swapchain : ISwapchain
{
    private const uint BufferCount = 3;
    private const DxgiFormat BackBufferFormat = DxgiFormat.B8G8R8A8_UNorm;
    private const TextureUsage BackBufferUsage = TextureUsage.RenderTarget | TextureUsage.CopySource;

    private readonly D3D12Device _device;
    private readonly IDXGISwapChain3 _swapchain;
    private readonly bool _tearingSupported;
    private readonly SwapChainFlags _flags;
    private readonly TextureHandle[] _buffers = new TextureHandle[BufferCount];

    /// <summary>
    /// Creates the swapchain for the surface the device was created with.
    /// </summary>
    public D3D12Swapchain(D3D12Device device, SwapchainDesc desc)
    {
        var surface = device.Surface ?? throw new InvalidOperationException("The device was created without a presentation surface.");
        _device = device;
        _tearingSupported = device.Factory.PresentAllowTearing;
        _flags = _tearingSupported ? SwapChainFlags.AllowTearing : SwapChainFlags.None;
        VSync = desc.VSync;
        var description = new SwapChainDescription1
        {
            Width = (uint)Math.Max(desc.Size.Width, 0),
            Height = (uint)Math.Max(desc.Size.Height, 0),
            Format = BackBufferFormat,
            SampleDescription = new SampleDescription(1, 0),
            BufferUsage = Usage.RenderTargetOutput,
            BufferCount = BufferCount,
            Scaling = Scaling.Stretch,
            SwapEffect = SwapEffect.FlipDiscard,
            AlphaMode = AlphaMode.Ignore,
            Flags = _flags
        };
        using var swapchain = device.Factory.CreateSwapChainForHwnd(device.Queue, surface.Win32Handle, description);
        _swapchain = swapchain.QueryInterface<IDXGISwapChain3>();
        var created = _swapchain.Description1;
        Size = new Extent2D((int)created.Width, (int)created.Height);
        RegisterBuffers();
    }

    /// <inheritdoc />
    public Format Format => Format.Bgra8Unorm;

    /// <inheritdoc />
    public Extent2D Size { get; private set; }

    /// <inheritdoc />
    public bool VSync { get; set; }

    /// <inheritdoc />
    public TextureHandle AcquireNextImage() => _buffers[_swapchain.CurrentBackBufferIndex];

    /// <inheritdoc />
    public void Present()
    {
        var flags = !VSync && _tearingSupported ? PresentFlags.AllowTearing : PresentFlags.None;
        _device.CheckDeviceResult(_swapchain.Present(VSync ? 1u : 0u, flags));
    }

    /// <inheritdoc />
    public void Resize(Extent2D size)
    {
        Size = size;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        _device.WaitIdle();
        DestroyBuffers();
        _device.CheckDeviceResult(_swapchain.ResizeBuffers(BufferCount, (uint)size.Width, (uint)size.Height, BackBufferFormat, _flags));
        RegisterBuffers();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _device.WaitIdle();
        DestroyBuffers();
        _swapchain.Dispose();
    }

    private void RegisterBuffers()
    {
        for (var i = 0u; i < BufferCount; i++)
        {
            var buffer = _swapchain.GetBuffer<ID3D12Resource>(i);
            buffer.Name = $"Swapchain buffer {i}";
            _buffers[i] = _device.RegisterTexture(buffer, new TextureDesc(Size.Width, Size.Height, 1, Format, BackBufferUsage));
        }
    }

    private void DestroyBuffers()
    {
        foreach (var buffer in _buffers)
        {
            _device.DestroyTextureNow(buffer);
        }
    }
}
