using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using SharpGen.Runtime;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using DxgiFormat = Vortice.DXGI.Format;
using DxgiResultCode = Vortice.DXGI.ResultCode;
using NativeCullMode = Vortice.Direct3D12.CullMode;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// The Direct3D 12 implementation of <see cref="IGpuDevice"/>.
/// </summary>
public sealed partial class D3D12Device : IGpuDevice
{
    private const int ResourceHeapSize = 262_144;
    private const int RenderTargetHeapSize = 1_024;
    private const int DepthStencilHeapSize = 1_024;
    private const int FramesInFlight = 2;
    private const long UploadSliceSize = 64L * 1024 * 1024;
    private const int MaxAnisotropy = 16;
    private const double NanosecondsPerSecond = 1_000_000_000d;
    private const int TimestampValidBits = 64;
    private const float ReversedZClearDepth = 0f;

    private static readonly BlendDescription _alphaBlend = new(Blend.SourceAlpha, Blend.InverseSourceAlpha, Blend.One, Blend.InverseSourceAlpha);
    private static readonly BlendDescription _transmittance = new(Blend.One, Blend.SourceAlpha, Blend.One, Blend.SourceAlpha);
    private static readonly RasterizerDescription _cullBack = RasterizerDescription.CullNone with { CullMode = NativeCullMode.Back };
    private static readonly InfoQueueFilter _ignoredMessages = new()
    {
        DenyList = new InfoQueueFilterDescription { Ids = [MessageId.ClearRenderTargetViewMismatchingClearValue] }
    };

    private readonly D3D12NativeDevice _native;
    private readonly ILogger _logger;
    private readonly ID3D12CommandQueue _queue;
    private readonly ID3D12Fence _fence;
    private readonly ID3D12CommandAllocator[] _allocators = new ID3D12CommandAllocator[FramesInFlight];
    private readonly ulong[] _frameFenceValues = new ulong[FramesInFlight];
    private readonly D3D12FrameTimestamps[] _timestamps = new D3D12FrameTimestamps[FramesInFlight];
    private readonly D3D12CommandList _commands;
    private readonly ID3D12RootSignature _rootSignature;
    private readonly D3D12DescriptorHeap _resourceHeap;
    private readonly D3D12DescriptorHeap _renderTargetHeap;
    private readonly D3D12DescriptorHeap _depthStencilHeap;
    private readonly ID3D12DescriptorHeap _samplerHeap;
    private readonly D3D12ResourceTable _resources;
    private readonly ReleaseQueue<Action> _releases = new();
    private readonly UploadRing _uploadRing = new(UploadSliceSize, FramesInFlight);
    private readonly BufferHandle _uploadBuffer;
    private readonly BindlessIndex _uploadView;
    private readonly nint _uploadAddress;
    private readonly ID3D12InfoQueue1? _infoQueue;
    private GCHandle _self;
    private uint _callbackCookie;
    private ulong _lastSignaledValue;
    private int _frameIndex;
    private bool _recording;
    private bool _disposed;

    private D3D12Device(D3D12NativeDevice native, ILogger logger)
    {
        _native = native;
        _logger = logger;
        var device = native.Device;
        if (native.Options.EnableValidation)
        {
            _infoQueue = RegisterValidationCallback(device);
        }

        _queue = device.CreateCommandQueue(CommandListType.Direct, CommandQueuePriority.Normal, CommandQueueFlags.None, 0);
        _queue.Name = "Direct queue";
        _fence = device.CreateFence(0, FenceFlags.None);
        _fence.Name = "Frame fence";
        for (var i = 0; i < FramesInFlight; i++)
        {
            _allocators[i] = device.CreateCommandAllocator(CommandListType.Direct);
            _allocators[i].Name = $"Frame {i} command allocator";
        }

        var list = device.CreateCommandList1<ID3D12GraphicsCommandList7>(CommandListType.Direct, CommandListFlags.None);
        list.Name = "Frame command list";
        _resourceHeap = new D3D12DescriptorHeap(device, new DescriptorHeapDescription(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, ResourceHeapSize, DescriptorHeapFlags.ShaderVisible, 0));
        _resourceHeap.Heap.Name = "Resource heap";
        _renderTargetHeap = new D3D12DescriptorHeap(device, new DescriptorHeapDescription(DescriptorHeapType.RenderTargetView, RenderTargetHeapSize, DescriptorHeapFlags.None, 0));
        _renderTargetHeap.Heap.Name = "Render target heap";
        _depthStencilHeap = new D3D12DescriptorHeap(device, new DescriptorHeapDescription(DescriptorHeapType.DepthStencilView, DepthStencilHeapSize, DescriptorHeapFlags.None, 0));
        _depthStencilHeap.Heap.Name = "Depth stencil heap";
        _samplerHeap = CreateSamplerHeap(device);
        _rootSignature = D3D12RootSignature.Create(device);
        _rootSignature.Name = "Global root signature";
        _resources = new D3D12ResourceTable(_renderTargetHeap, _depthStencilHeap);
        _commands = new D3D12CommandList(list, _resources);

        var ringSize = UploadSliceSize * FramesInFlight;
        _uploadBuffer = CreateBuffer(new BufferDesc(ringSize, 0, BufferUsage.ShaderResource | BufferUsage.Index, MemoryKind.Upload), "Upload ring");
        _uploadView = CreateShaderResourceView(_uploadBuffer, new BufferViewDesc(BufferViewKind.Raw, 0, ringSize));
        _uploadAddress = _resources.Get(_uploadBuffer).MappedAddress;
        for (var i = 0; i < FramesInFlight; i++)
        {
            _timestamps[i] = CreateFrameTimestamps(i);
        }

        _queue.GetTimestampFrequency(out var timestampFrequency).CheckError();
        var adapter = native.Adapter.Description1;
        var isSoftware = native.Options.Adapter == GpuAdapterKind.Software || (adapter.Flags & AdapterFlags.Software) != 0;
        Capabilities = new GpuCapabilities(adapter.Description, GpuBackend.D3D12, isSoftware, MaxAnisotropy, NanosecondsPerSecond / timestampFrequency);
    }

    /// <inheritdoc />
    public GpuBackend Backend => GpuBackend.D3D12;

    /// <inheritdoc />
    public GpuCapabilities Capabilities { get; }

    /// <inheritdoc />
    public GpuDiagnostics Diagnostics { get; } = new();

    /// <inheritdoc />
    public GpuTimestamps CompletedTimestamps { get; private set; } = new(0, new ulong[TimestampQueries.Capacity]);

    /// <summary>
    /// The DXGI factory that creates swapchains.
    /// </summary>
    internal IDXGIFactory6 Factory => _native.Factory;

    /// <summary>
    /// The direct queue swapchains present on.
    /// </summary>
    internal ID3D12CommandQueue Queue => _queue;

    /// <summary>
    /// The surface passed at creation, if any.
    /// </summary>
    internal IPresentationSurface? Surface => _native.Options.Surface;

    private ulong PendingFenceValue => _lastSignaledValue + 1;

    /// <inheritdoc />
    public TextureHandle CreateTexture(TextureDesc desc, string debugName)
    {
        TextureDescValidator.Validate(desc);
        var flags = ResourceFlags.None;
        if (desc.Usage.HasFlag(TextureUsage.RenderTarget))
        {
            flags |= ResourceFlags.AllowRenderTarget;
        }

        if (desc.Usage.HasFlag(TextureUsage.UnorderedAccess))
        {
            flags |= ResourceFlags.AllowUnorderedAccess;
        }

        ClearValue? optimizedClear = null;
        if (desc.Usage.HasFlag(TextureUsage.DepthStencil))
        {
            flags |= ResourceFlags.AllowDepthStencil;
            optimizedClear = new ClearValue(D3D12Formats.ToDepthStencilView(desc.Format), ReversedZClearDepth, 0);
        }

        var description = ResourceDescription1.Texture2D(D3D12Formats.ToResource(desc), (ulong)desc.Width, (uint)desc.Height, (ushort)desc.ArrayLayers, (ushort)desc.MipLevels, flags: flags);
        var resource = _native.Device.CreateCommittedResource3<ID3D12Resource>(HeapProperties.DefaultHeapProperties, HeapFlags.None, description, BarrierLayout.Common, optimizedClear, null, null);
        resource.Name = debugName;
        return RegisterTexture(resource, desc);
    }

    /// <inheritdoc />
    public unsafe BufferHandle CreateBuffer(BufferDesc desc, string debugName)
    {
        var flags = desc.Usage.HasFlag(BufferUsage.UnorderedAccess) ? ResourceFlags.AllowUnorderedAccess : ResourceFlags.None;
        var heap = desc.Memory switch
        {
            MemoryKind.DeviceLocal => HeapProperties.DefaultHeapProperties,
            MemoryKind.Upload => HeapProperties.UploadHeapProperties,
            MemoryKind.Readback => HeapProperties.ReadbackHeapProperties,
            _ => throw new ArgumentOutOfRangeException(nameof(desc), desc.Memory, null)
        };
        var resource = _native.Device.CreateCommittedResource3<ID3D12Resource>(heap, HeapFlags.None, ResourceDescription1.Buffer((ulong)desc.Size, flags), BarrierLayout.Undefined, null, null, null);
        resource.Name = debugName;
        var mapped = desc.Memory == MemoryKind.DeviceLocal ? 0 : (nint)resource.Map<byte>(0);
        return _resources.Add(new D3D12Buffer(resource, desc, mapped));
    }

    /// <inheritdoc />
    public PipelineHandle CreateGraphicsPipeline(GraphicsPipelineDesc desc, string debugName)
    {
        var description = new GraphicsPipelineStateDescription
        {
            RootSignature = _rootSignature,
            VertexShader = desc.Vertex.Code,
            PixelShader = desc.Pixel.Code,
            BlendState = DescribeBlend(desc.Blend),
            SampleMask = uint.MaxValue,
            RasterizerState = DescribeRasterizer(desc),
            DepthStencilState = DescribeDepthStencil(desc.Depth),
            PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
            RenderTargetFormats = desc.ColorFormats.Select(format => D3D12Formats.ToDxgi(format)).ToArray(),
            DepthStencilFormat = desc.Depth is null ? DxgiFormat.Unknown : D3D12Formats.ToDepthStencilView(desc.Depth.Format),
            SampleDescription = SampleDescription.Default
        };
        var state = _native.Device.CreateGraphicsPipelineState<ID3D12PipelineState>(description);
        state.Name = debugName;
        return _resources.Add(new D3D12Pipeline(state, false));
    }

    /// <inheritdoc />
    public PipelineHandle CreateComputePipeline(ComputePipelineDesc desc, string debugName)
    {
        var description = new ComputePipelineStateDescription
        {
            RootSignature = _rootSignature,
            ComputeShader = desc.Compute.Code
        };
        var state = _native.Device.CreateComputePipelineState<ID3D12PipelineState>(description);
        state.Name = debugName;
        return _resources.Add(new D3D12Pipeline(state, true));
    }

    /// <inheritdoc />
    public BindlessIndex CreateShaderResourceView(TextureHandle texture, TextureViewDesc view)
    {
        var bound = _resources.Get(texture);
        TextureViewDescValidator.ValidateShaderResource(bound.Desc, view);
        var index = _resourceHeap.Allocate();
        _native.Device.CreateShaderResourceView(bound.Resource, D3D12TextureViews.DescribeShaderResource(view), _resourceHeap.GetCpuHandle(index));
        return index;
    }

    /// <inheritdoc />
    public BindlessIndex CreateUnorderedAccessView(TextureHandle texture, TextureViewDesc view)
    {
        var bound = _resources.Get(texture);
        TextureViewDescValidator.ValidateUnorderedAccess(bound.Desc, view);
        var index = _resourceHeap.Allocate();
        _native.Device.CreateUnorderedAccessView(bound.Resource, null, D3D12TextureViews.DescribeUnorderedAccess(view), _resourceHeap.GetCpuHandle(index));
        return index;
    }

    /// <inheritdoc />
    public BindlessIndex CreateShaderResourceView(BufferHandle buffer, BufferViewDesc view)
    {
        var bound = _resources.Get(buffer);
        var description = D3D12BufferViews.DescribeShaderResource(bound.Desc, view);
        var index = _resourceHeap.Allocate();
        _native.Device.CreateShaderResourceView(bound.Resource, description, _resourceHeap.GetCpuHandle(index));
        return index;
    }

    /// <inheritdoc />
    public BindlessIndex CreateUnorderedAccessView(BufferHandle buffer, BufferViewDesc view)
    {
        var bound = _resources.Get(buffer);
        var description = D3D12BufferViews.DescribeUnorderedAccess(bound.Desc, view);
        var index = _resourceHeap.Allocate();
        _native.Device.CreateUnorderedAccessView(bound.Resource, null, description, _resourceHeap.GetCpuHandle(index));
        return index;
    }

    /// <inheritdoc />
    public void Release(TextureHandle texture)
    {
        var released = _resources.Remove(texture);
        _releases.Enqueue(() => DestroyTexture(released), PendingFenceValue);
    }

    /// <inheritdoc />
    public void Release(BufferHandle buffer)
    {
        var released = _resources.Remove(buffer);
        _releases.Enqueue(() => _resources.Destroy(released.Resource), PendingFenceValue);
    }

    /// <inheritdoc />
    public void Release(BindlessIndex view) => _releases.Enqueue(() => _resourceHeap.Free(view), PendingFenceValue);

    /// <inheritdoc />
    public void Release(PipelineHandle pipeline)
    {
        var released = _resources.Remove(pipeline);
        _releases.Enqueue(() => _resources.Destroy(released.State), PendingFenceValue);
    }

    /// <inheritdoc />
    public unsafe Span<byte> MapBuffer(BufferHandle buffer)
    {
        var bound = _resources.Get(buffer);
        if (bound.MappedAddress == 0)
        {
            throw new InvalidOperationException($"Buffer {buffer.Index} lives in device-local memory and cannot be mapped.");
        }

        return new Span<byte>((void*)bound.MappedAddress, checked((int)bound.Desc.Size));
    }

    /// <inheritdoc />
    public ISwapchain CreateSwapchain(SwapchainDesc desc) => new D3D12Swapchain(this, desc);

    /// <inheritdoc />
    public ICommandList BeginFrame()
    {
        if (_recording)
        {
            throw new InvalidOperationException("BeginFrame was called while a frame is recording.");
        }

        var slot = _frameIndex % FramesInFlight;
        WaitForFence(_frameFenceValues[slot]);
        var completed = _fence.CompletedValue;
        foreach (var release in _releases.Retire(completed))
        {
            release();
        }

        _uploadRing.BeginFrame(PendingFenceValue, completed);
        var timestamps = _timestamps[slot];
        PublishTimestamps(timestamps);
        timestamps.FrameNumber = PendingFenceValue;
        _allocators[slot].Reset();
        _commands.Reset(_allocators[slot], timestamps);
        _commands.Native.SetDescriptorHeaps([_resourceHeap.Heap, _samplerHeap]);
        _commands.Native.SetGraphicsRootSignature(_rootSignature);
        _commands.Native.SetComputeRootSignature(_rootSignature);
        _recording = true;
        return _commands;
    }

    /// <inheritdoc />
    public void EndFrame(ICommandList commands)
    {
        if (!_recording || !ReferenceEquals(commands, _commands))
        {
            throw new InvalidOperationException("EndFrame needs the command list of the frame that is recording.");
        }

        _recording = false;
        _commands.ResolveTimestamps();
        try
        {
            _commands.Native.Close();
            _queue.ExecuteCommandList(_commands.Native);
            _lastSignaledValue++;
            _queue.Signal(_fence, _lastSignaledValue).CheckError();
        }
        catch (SharpGenException exception) when (IsDeviceLoss(exception.ResultCode))
        {
            LogDeviceRemoved(_native.Device.DeviceRemovedReason.Code);
            throw;
        }

        _frameFenceValues[_frameIndex % FramesInFlight] = _lastSignaledValue;
        _frameIndex++;
    }

    /// <inheritdoc />
    public long MeasureUploadSpace(int alignment) => _uploadRing.MeasureSpace(alignment);

    /// <inheritdoc />
    public UploadAllocation AllocateUpload(int size, int alignment)
    {
        var offset = _uploadRing.Allocate(size, alignment);
        return new UploadAllocation(_uploadBuffer, offset, size, _uploadView, _uploadAddress + (nint)offset);
    }

    /// <inheritdoc />
    public void WaitIdle()
    {
        if (_recording)
        {
            throw new InvalidOperationException("WaitIdle was called while a frame is recording.");
        }

        _lastSignaledValue++;
        CheckDeviceResult(_queue.Signal(_fence, _lastSignaledValue));
        WaitForFence(_lastSignaledValue);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _recording = false;
        WaitIdle();
        foreach (var release in _releases.Retire(ulong.MaxValue))
        {
            release();
        }

        _resources.DestroyAll();
        foreach (var timestamps in _timestamps)
        {
            timestamps.Heap.Dispose();
        }

        _commands.Native.Dispose();
        foreach (var allocator in _allocators)
        {
            allocator.Dispose();
        }

        _rootSignature.Dispose();
        _samplerHeap.Dispose();
        _depthStencilHeap.Dispose();
        _renderTargetHeap.Dispose();
        _resourceHeap.Dispose();
        _fence.Dispose();
        _queue.Dispose();
        UnregisterValidationCallback();
        _infoQueue?.Dispose();
        _native.Dispose();
    }

    /// <summary>
    /// Stores a texture created elsewhere, such as a swapchain buffer, with the render target or depth stencil view its usage asks for.
    /// </summary>
    internal TextureHandle RegisterTexture(ID3D12Resource resource, TextureDesc desc)
    {
        BindlessIndex? renderTargetView = null;
        if (desc.Usage.HasFlag(TextureUsage.RenderTarget))
        {
            var index = _renderTargetHeap.Allocate();
            _native.Device.CreateRenderTargetView(resource, null, _renderTargetHeap.GetCpuHandle(index));
            renderTargetView = index;
        }

        var layerCount = desc.Usage.HasFlag(TextureUsage.DepthStencil) ? desc.ArrayLayers : 0;
        var depthStencilViews = new D3D12DepthStencilViews[layerCount];
        for (var layer = 0; layer < layerCount; layer++)
        {
            depthStencilViews[layer] = new D3D12DepthStencilViews(
                CreateDepthStencilView(resource, desc.Format, layer, DepthStencilViewFlags.None),
                CreateDepthStencilView(resource, desc.Format, layer, DepthStencilViewFlags.ReadOnlyDepth));
        }

        return _resources.Add(new D3D12Texture(resource, desc, renderTargetView, depthStencilViews));
    }

    /// <summary>
    /// Destroys a texture immediately. The caller guarantees the GPU no longer uses it.
    /// </summary>
    internal void DestroyTextureNow(TextureHandle texture) => DestroyTexture(_resources.Remove(texture));

    /// <summary>
    /// Throws for a failed DXGI or Direct3D 12 result, logging the removal reason first when the device was lost.
    /// </summary>
    internal void CheckDeviceResult(Result result)
    {
        if (result.Success)
        {
            return;
        }

        if (IsDeviceLoss(result))
        {
            LogDeviceRemoved(_native.Device.DeviceRemovedReason.Code);
        }

        result.CheckError();
    }

    private static bool IsDeviceLoss(Result result) =>
        result == DxgiResultCode.DeviceRemoved || result == DxgiResultCode.DeviceReset || result == DxgiResultCode.DeviceHung;

    private static BlendDescription DescribeBlend(BlendMode blend) => blend switch
    {
        BlendMode.Opaque => BlendDescription.Opaque,
        BlendMode.AlphaBlend => _alphaBlend,
        BlendMode.Transmittance => _transmittance,
        _ => throw new ArgumentOutOfRangeException(nameof(blend), blend, null)
    };

    private static RasterizerDescription DescribeRasterizer(GraphicsPipelineDesc desc)
    {
        var rasterizer = desc.Cull == CullMode.Back ? _cullBack : RasterizerDescription.CullNone;
        return rasterizer with { DepthClipEnable = desc.Depth is not { Clamp: true } };
    }

    private static DepthStencilDescription DescribeDepthStencil(DepthTest? depth)
    {
        if (depth is null)
        {
            return DepthStencilDescription.None;
        }

        var compare = depth.Compare switch
        {
            DepthCompare.Greater => ComparisonFunction.Greater,
            DepthCompare.GreaterEqual => ComparisonFunction.GreaterEqual,
            _ => throw new ArgumentOutOfRangeException(nameof(depth), depth.Compare, null)
        };
        return new DepthStencilDescription(true, depth.Write ? DepthWriteMask.All : DepthWriteMask.Zero, compare);
    }

    private static ID3D12DescriptorHeap CreateSamplerHeap(ID3D12Device device)
    {
        var slots = Enum.GetValues<SamplerSlot>();
        var heap = device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.Sampler, (uint)slots.Length, DescriptorHeapFlags.ShaderVisible, 0));
        heap.Name = "Sampler heap";
        var start = heap.GetCPUDescriptorHandleForHeapStart();
        var increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.Sampler);
        foreach (var slot in slots)
        {
            var description = D3D12Samplers.Describe(slot);
            device.CreateSampler(ref description, new CpuDescriptorHandle(start, (int)slot, increment));
        }

        return heap;
    }

    private ID3D12InfoQueue1? RegisterValidationCallback(ID3D12Device device)
    {
        var infoQueue = device.QueryInterfaceOrNull<ID3D12InfoQueue1>();
        if (infoQueue is null)
        {
            LogInfoQueueUnavailable(_logger);
            return null;
        }

        infoQueue.PushStorageFilter(_ignoredMessages);
        _self = GCHandle.Alloc(this);
        _callbackCookie = D3D12MessageCallback.Register(infoQueue, GCHandle.ToIntPtr(_self));
        return infoQueue;
    }

    private void UnregisterValidationCallback()
    {
        if (_infoQueue is not null && _self.IsAllocated)
        {
            D3D12MessageCallback.Unregister(_infoQueue, _callbackCookie);
            _self.Free();
        }
    }

    /// <summary>
    /// Logs a debug layer message at its severity and counts errors and corruption in <see cref="Diagnostics"/>.
    /// </summary>
    internal void RouteValidationMessage(MessageSeverity severity, MessageId id, string description)
    {
        switch (severity)
        {
            case MessageSeverity.Corruption or MessageSeverity.Error:
                LogValidationError(id, description);
                Diagnostics.RecordValidationError();
                break;
            case MessageSeverity.Warning:
                LogValidationWarning(id, description);
                break;
            default:
                LogValidationInfo(id, description);
                break;
        }
    }

    private D3D12FrameTimestamps CreateFrameTimestamps(int slot)
    {
        var heap = _native.Device.CreateQueryHeap<ID3D12QueryHeap>(new QueryHeapDescription(QueryHeapType.Timestamp, TimestampQueries.Capacity));
        heap.Name = $"Frame {slot} timestamp queries";
        var readback = CreateBuffer(new BufferDesc(TimestampQueries.Capacity * sizeof(ulong), 0, BufferUsage.CopyDest, MemoryKind.Readback), $"Frame {slot} timestamp readback");
        return new D3D12FrameTimestamps(heap, readback);
    }

    private void PublishTimestamps(D3D12FrameTimestamps timestamps)
    {
        if (timestamps.FrameNumber != 0)
        {
            var values = MemoryMarshal.Cast<byte, ulong>(MapBuffer(timestamps.Readback));
            CompletedTimestamps = new GpuTimestamps(timestamps.FrameNumber, timestamps.Writes.Collect(values, TimestampValidBits));
        }

        timestamps.Writes.Clear();
    }

    private void WaitForFence(ulong value)
    {
        if (_fence.CompletedValue < value)
        {
            CheckDeviceResult(_fence.SetEventOnCompletion(value, IntPtr.Zero));
        }
    }

    private void DestroyTexture(D3D12Texture texture)
    {
        if (texture.RenderTargetView is { } view)
        {
            _renderTargetHeap.Free(view);
        }

        foreach (var depthViews in texture.DepthStencilViews)
        {
            _depthStencilHeap.Free(depthViews.Writable);
            _depthStencilHeap.Free(depthViews.ReadOnly);
        }

        _resources.Destroy(texture.Resource);
    }

    private BindlessIndex CreateDepthStencilView(ID3D12Resource resource, Format format, int layer, DepthStencilViewFlags flags)
    {
        var index = _depthStencilHeap.Allocate();
        var view = new DepthStencilViewDescription
        {
            Format = D3D12Formats.ToDepthStencilView(format),
            ViewDimension = DepthStencilViewDimension.Texture2DArray,
            Flags = flags,
            Texture2DArray = new Texture2DArrayDepthStencilView { MipSlice = 0, FirstArraySlice = (uint)layer, ArraySize = 1 }
        };
        _native.Device.CreateDepthStencilView(resource, view, _depthStencilHeap.GetCpuHandle(index));
        return index;
    }
}
