using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Vortice.Vulkan;
using static Vortice.Vulkan.Vma;
using static Vortice.Vulkan.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// The Vulkan 1.3 implementation of <see cref="IGpuDevice"/>.
/// </summary>
public sealed unsafe partial class VulkanDevice : IGpuDevice
{
    private const int FramesInFlight = 2;
    private const long UploadSliceSize = 64L * 1024 * 1024;
    private const string ValidationLayer = "VK_LAYER_KHRONOS_validation";
    private const string DebugUtilsExtension = "VK_EXT_debug_utils";

    private readonly ILogger _logger;
    private readonly GCHandle _self;
    private readonly HandlePool<VulkanTexture> _textures = new();
    private readonly HandlePool<VulkanBuffer> _buffers = new();
    private readonly HandlePool<VulkanPipeline> _pipelines = new();
    private readonly HashSet<TextureHandle> _ownedTextures = [];
    private readonly HashSet<BufferHandle> _ownedBuffers = [];
    private readonly HashSet<PipelineHandle> _ownedPipelines = [];
    private readonly Dictionary<BindlessIndex, VkImageView> _views = [];
    private readonly DescriptorAllocator _descriptors = new(VulkanBindingModel.ResourceHeapSize);
    private readonly UploadRing _uploadRing = new(UploadSliceSize, FramesInFlight);
    private readonly ReleaseQueue<Action> _releases = new();
    private readonly List<VulkanFrame> _frames = [];
    private readonly VkInstance _instance;
    private readonly VkInstanceApi _instanceApi;
    private readonly VkDebugUtilsMessengerEXT _messenger;
    private readonly VkSurfaceKHR _surface;
    private readonly VulkanAdapter _adapter;
    private readonly VkDevice _device;
    private readonly VkDeviceApi _api;
    private readonly uint _queueFamily;
    private readonly int _timestampValidBits;
    private readonly ulong[] _timestampValues = new ulong[TimestampQueries.Capacity];
    private readonly VkQueue _queue;
    private readonly VmaAllocator _allocator;
    private readonly VulkanBindingModel _bindingModel;
    private readonly VulkanPipelineFactory _pipelineFactory;
    private readonly VkSemaphore _timeline;
    private readonly BufferHandle _uploadBuffer;
    private readonly BindlessIndex _uploadView;
    private readonly nint _uploadMapped;
    private VulkanPresentation? _presentation;
    private ulong _submittedValue;
    private bool _frameOpen;
    private bool _disposed;

    private VulkanDevice(GpuDeviceOptions options, ILogger logger)
    {
        _logger = logger;
        _self = GCHandle.Alloc(this);
        try
        {
            vkInitialize().Check();
            DebugUtilsEnabled = options.EnableValidation && IsValidationLayerAvailable();
            _instance = CreateInstance(options.Surface);
            _instanceApi = GetApi(_instance);
            _messenger = DebugUtilsEnabled ? CreateMessenger() : VkDebugUtilsMessengerEXT.Null;
            _surface = options.Surface is null ? VkSurfaceKHR.Null : new VkSurfaceKHR(options.Surface.CreateVulkanSurface(_instance.Handle));
            _adapter = SelectAdapter(options.Adapter);
            _queueFamily = _adapter.FindQueueFamily(_surface) ?? throw new GpuDeviceUnavailableException(GpuDeviceUnavailableReason.MissingCapabilities, ["graphics and compute queue"]);
            _timestampValidBits = _adapter.GetTimestampValidBits(_queueFamily);
            _device = CreateLogicalDevice();
            _api = GetApi(_instance, _device);
            _api.vkGetDeviceQueue(_queueFamily, 0, out _queue);
            _allocator = CreateAllocator();
            _bindingModel = new VulkanBindingModel(_api, _adapter.Properties.limits);
            _pipelineFactory = new VulkanPipelineFactory(_api, _bindingModel.PipelineLayout);
            _timeline = CreateTimeline();
            CreateFrames();
            _uploadBuffer = CreateUploadRingBuffer();
            var uploadBuffer = Resolve(_uploadBuffer);
            _uploadMapped = uploadBuffer.Mapped;
            _uploadView = CreateShaderResourceView(_uploadBuffer, new BufferViewDesc(BufferViewKind.Raw, 0, UploadSliceSize * FramesInFlight));
            _bindingModel.WriteConstantBuffer(uploadBuffer.Buffer);
            var limits = _adapter.Properties.limits;
            Capabilities = new GpuCapabilities(
                _adapter.Name,
                GpuBackend.Vulkan,
                _adapter.Properties.deviceType == VkPhysicalDeviceType.Cpu,
                (int)limits.maxSamplerAnisotropy,
                limits.timestampPeriod);
            LogDeviceCreated(_adapter.Name, Capabilities.IsSoftware);
        }
        catch
        {
            DestroyNativeObjects();
            throw;
        }
    }

    /// <inheritdoc />
    public GpuBackend Backend => GpuBackend.Vulkan;

    /// <inheritdoc />
    public GpuCapabilities Capabilities { get; }

    /// <inheritdoc />
    public GpuDiagnostics Diagnostics { get; } = new();

    /// <inheritdoc />
    public GpuTimestamps CompletedTimestamps { get; private set; } = new(0, new ulong[TimestampQueries.Capacity]);

    /// <summary>
    /// Whether <c>VK_EXT_debug_utils</c> names objects and labels command buffers.
    /// </summary>
    internal bool DebugUtilsEnabled { get; }

    /// <summary>
    /// The device functions.
    /// </summary>
    internal VkDeviceApi Api => _api;

    /// <summary>
    /// The instance functions.
    /// </summary>
    internal VkInstanceApi InstanceApi => _instanceApi;

    /// <summary>
    /// The physical device.
    /// </summary>
    internal VkPhysicalDevice PhysicalDevice => _adapter.Handle;

    /// <summary>
    /// The surface passed in <see cref="GpuDeviceOptions"/>, or a null handle for a headless device.
    /// </summary>
    internal VkSurfaceKHR Surface => _surface;

    /// <summary>
    /// The graphics, compute, and present queue.
    /// </summary>
    internal VkQueue Queue => _queue;

    /// <summary>
    /// The shared descriptor sets and pipeline layout.
    /// </summary>
    internal VulkanBindingModel BindingModel => _bindingModel;

    /// <summary>
    /// The frame slot the current or next frame records into.
    /// </summary>
    internal int FrameSlot => (int)(_submittedValue % FramesInFlight);

    /// <summary>
    /// Creates a Vulkan device.
    /// </summary>
    /// <param name="options">The adapter kind, the validation switch, and the optional presentation surface.</param>
    /// <param name="loggerFactory">Creates the device's logger.</param>
    /// <returns>The device.</returns>
    /// <exception cref="GpuDeviceUnavailableException">No adapter matches, the adapter lacks a required capability, or a Vulkan call failed.</exception>
    public static VulkanDevice Create(GpuDeviceOptions options, ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger<VulkanDevice>();
        try
        {
            return new VulkanDevice(options, logger);
        }
        catch (VulkanResultException exception)
        {
            LogCreationFailed(logger, exception.Result, exception);
            throw new GpuDeviceUnavailableException(exception);
        }
    }

    /// <inheritdoc />
    public TextureHandle CreateTexture(TextureDesc desc, string debugName)
    {
        TextureDescValidator.Validate(desc);
        var imageInfo = new VkImageCreateInfo
        {
            flags = desc.Dimension == TextureDimension.Cube ? VkImageCreateFlags.CubeCompatible : VkImageCreateFlags.None,
            imageType = VkImageType.Image2D,
            format = VulkanFormats.ToVk(desc.Format),
            extent = new VkExtent3D((uint)desc.Width, (uint)desc.Height, 1),
            mipLevels = (uint)desc.MipLevels,
            arrayLayers = (uint)desc.ArrayLayers,
            samples = VkSampleCountFlags.Count1,
            tiling = VkImageTiling.Optimal,
            usage = VulkanFormats.ToVk(desc.Usage),
            sharingMode = VkSharingMode.Exclusive,
            initialLayout = VkImageLayout.Undefined
        };
        var allocationInfo = new VmaAllocationCreateInfo { usage = VmaMemoryUsage.Auto };
        vmaCreateImage(_allocator, in imageInfo, in allocationInfo, out var image, out var allocation).Check();
        NameObject(new VkDebugUtilsObjectNameInfoEXT { objectType = VkObjectType.Image, objectHandle = image.Handle }, debugName);
        var layerCount = desc.Usage.HasFlag(TextureUsage.RenderTarget) || desc.Usage.HasFlag(TextureUsage.DepthStencil) ? desc.ArrayLayers : 0;
        var attachmentViews = new VkImageView[layerCount];
        for (var layer = 0; layer < layerCount; layer++)
        {
            attachmentViews[layer] = CreateImageView(image, desc.Format, VkImageViewType.Image2D, new SubresourceRange(0, 1, layer, 1));
        }

        var slot = _textures.Add(new VulkanTexture(image, allocation, attachmentViews, desc));
        var handle = new TextureHandle(slot.Index, slot.Generation);
        _ownedTextures.Add(handle);
        return handle;
    }

    /// <inheritdoc />
    public BufferHandle CreateBuffer(BufferDesc desc, string debugName)
    {
        var bufferInfo = new VkBufferCreateInfo
        {
            size = (ulong)desc.Size,
            usage = VulkanFormats.ToVk(desc.Usage),
            sharingMode = VkSharingMode.Exclusive
        };
        var handle = AddBuffer(bufferInfo, desc.Memory);
        NameBuffer(handle, debugName);
        return handle;
    }

    /// <inheritdoc />
    public PipelineHandle CreateGraphicsPipeline(GraphicsPipelineDesc desc, string debugName) =>
        AddPipeline(new VulkanPipeline(_pipelineFactory.CreateGraphics(desc), VkPipelineBindPoint.Graphics), debugName);

    /// <inheritdoc />
    public PipelineHandle CreateComputePipeline(ComputePipelineDesc desc, string debugName) =>
        AddPipeline(new VulkanPipeline(_pipelineFactory.CreateCompute(desc), VkPipelineBindPoint.Compute), debugName);

    /// <inheritdoc />
    public BindlessIndex CreateShaderResourceView(TextureHandle texture, TextureViewDesc view)
    {
        var resolved = Resolve(texture);
        TextureViewDescValidator.ValidateShaderResource(resolved.Desc, view);
        var imageView = CreateImageView(resolved.Image, view);
        var index = _descriptors.Allocate();
        _bindingModel.WriteSampledImage(index, imageView);
        _views.Add(index, imageView);
        return index;
    }

    /// <inheritdoc />
    public BindlessIndex CreateUnorderedAccessView(TextureHandle texture, TextureViewDesc view)
    {
        var resolved = Resolve(texture);
        TextureViewDescValidator.ValidateUnorderedAccess(resolved.Desc, view);
        var imageView = CreateImageView(resolved.Image, view);
        var index = _descriptors.Allocate();
        _bindingModel.WriteStorageImage(index, imageView);
        _views.Add(index, imageView);
        return index;
    }

    /// <inheritdoc />
    public BindlessIndex CreateShaderResourceView(BufferHandle buffer, BufferViewDesc view) => CreateStorageBufferView(buffer, view);

    /// <inheritdoc />
    public BindlessIndex CreateUnorderedAccessView(BufferHandle buffer, BufferViewDesc view) => CreateStorageBufferView(buffer, view);

    private BindlessIndex CreateStorageBufferView(BufferHandle buffer, BufferViewDesc view)
    {
        var range = new VkDescriptorBufferInfo
        {
            buffer = Resolve(buffer).Buffer,
            offset = (ulong)view.Offset,
            range = (ulong)view.Size
        };
        var index = _descriptors.Allocate();
        _bindingModel.WriteStorageBuffer(index, range);
        _views.Add(index, VkImageView.Null);
        return index;
    }

    /// <inheritdoc />
    public void Release(TextureHandle texture)
    {
        var released = _textures.Remove(new PoolSlot(texture.Index, texture.Generation));
        _ownedTextures.Remove(texture);
        _releases.Enqueue(() => DestroyTexture(released), _submittedValue + 1);
    }

    /// <inheritdoc />
    public void Release(BufferHandle buffer)
    {
        var released = _buffers.Remove(new PoolSlot(buffer.Index, buffer.Generation));
        _ownedBuffers.Remove(buffer);
        _releases.Enqueue(() => vmaDestroyBuffer(_allocator, released.Buffer, released.Allocation), _submittedValue + 1);
    }

    /// <inheritdoc />
    public void Release(BindlessIndex view)
    {
        if (!_views.Remove(view, out var imageView))
        {
            throw new InvalidOperationException($"Descriptor {view.Value} is not a live view.");
        }

        _releases.Enqueue(() => DestroyView(view, imageView), _submittedValue + 1);
    }

    /// <inheritdoc />
    public void Release(PipelineHandle pipeline)
    {
        var released = _pipelines.Remove(new PoolSlot(pipeline.Index, pipeline.Generation));
        _ownedPipelines.Remove(pipeline);
        _releases.Enqueue(() => _api.vkDestroyPipeline(released.Pipeline), _submittedValue + 1);
    }

    /// <inheritdoc />
    public Span<byte> MapBuffer(BufferHandle buffer)
    {
        var resolved = Resolve(buffer);
        if (resolved.Memory == MemoryKind.DeviceLocal)
        {
            throw new InvalidOperationException("Device-local buffers cannot be mapped.");
        }

        return new Span<byte>((void*)resolved.Mapped, checked((int)resolved.Size));
    }

    /// <inheritdoc />
    public ISwapchain CreateSwapchain(SwapchainDesc desc)
    {
        if (_surface.IsNull)
        {
            throw new InvalidOperationException("The device was created without a presentation surface.");
        }

        return new VulkanSwapchain(this, desc);
    }

    /// <inheritdoc />
    public ICommandList BeginFrame()
    {
        if (_frameOpen)
        {
            throw new InvalidOperationException("EndFrame must run before the next BeginFrame.");
        }

        var signalValue = _submittedValue + 1;
        if (signalValue > FramesInFlight)
        {
            WaitForTimeline(signalValue - FramesInFlight);
        }

        var completedValue = ReadTimeline();
        var frame = _frames[FrameSlot];
        ThrowOnFailure(_api.vkResetCommandPool(frame.Pool, VkCommandPoolResetFlags.None));
        _uploadRing.BeginFrame(signalValue, completedValue);
        RetireReleases(completedValue);
        PublishTimestamps(frame.Commands.Timestamps);
        frame.Commands.Timestamps.FrameNumber = signalValue;

        var beginInfo = new VkCommandBufferBeginInfo { flags = VkCommandBufferUsageFlags.OneTimeSubmit };
        ThrowOnFailure(_api.vkBeginCommandBuffer(frame.Commands.Handle, &beginInfo));
        frame.Commands.ResetTimestamps();
        _bindingModel.Bind(frame.Commands.Handle, 0);
        _frameOpen = true;
        return frame.Commands;
    }

    /// <inheritdoc />
    public void EndFrame(ICommandList commands)
    {
        var frame = _frames[FrameSlot];
        if (!_frameOpen || !ReferenceEquals(commands, frame.Commands))
        {
            throw new InvalidOperationException("EndFrame takes the command list of the open frame.");
        }

        MakeWritesHostVisible(frame.Commands.Handle);
        ThrowOnFailure(_api.vkEndCommandBuffer(frame.Commands.Handle));
        var signalValue = _submittedValue + 1;
        var commandInfo = new VkCommandBufferSubmitInfo { commandBuffer = frame.Commands.Handle };
        var signals = stackalloc VkSemaphoreSubmitInfo[2];
        signals[0] = new VkSemaphoreSubmitInfo { semaphore = _timeline, value = signalValue, stageMask = VkPipelineStageFlags2.AllCommands };
        var wait = new VkSemaphoreSubmitInfo();
        var submitInfo = new VkSubmitInfo2
        {
            commandBufferInfoCount = 1,
            pCommandBufferInfos = &commandInfo,
            signalSemaphoreInfoCount = 1,
            pSignalSemaphoreInfos = signals
        };
        if (_presentation is { } presentation)
        {
            wait = new VkSemaphoreSubmitInfo { semaphore = presentation.ImageAcquired, stageMask = VkPipelineStageFlags2.AllCommands };
            signals[1] = new VkSemaphoreSubmitInfo { semaphore = presentation.RenderFinished, stageMask = VkPipelineStageFlags2.AllCommands };
            submitInfo.waitSemaphoreInfoCount = 1;
            submitInfo.pWaitSemaphoreInfos = &wait;
            submitInfo.signalSemaphoreInfoCount = 2;
        }

        ThrowOnFailure(_api.vkQueueSubmit2(_queue, 1, &submitInfo, VkFence.Null));
        _submittedValue = signalValue;
        _presentation = null;
        _frameOpen = false;
    }

    /// <inheritdoc />
    public long MeasureUploadSpace(int alignment) => _uploadRing.MeasureSpace(alignment);

    /// <inheritdoc />
    public UploadAllocation AllocateUpload(int size, int alignment)
    {
        var offset = _uploadRing.Allocate(size, alignment);
        return new UploadAllocation(_uploadBuffer, offset, size, _uploadView, _uploadMapped + (nint)offset);
    }

    /// <inheritdoc />
    public void WaitIdle()
    {
        ThrowOnFailure(_api.vkDeviceWaitIdle());
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        var idle = _api.vkDeviceWaitIdle();
        if (idle != VkResult.Success)
        {
            LogDisposeWaitFailed(idle);
        }

        DestroyNativeObjects();
    }

    /// <summary>
    /// Returns the native texture behind a live handle.
    /// </summary>
    internal VulkanTexture Resolve(TextureHandle texture) => _textures.Get(new PoolSlot(texture.Index, texture.Generation));

    /// <summary>
    /// Returns the native buffer behind a live handle.
    /// </summary>
    internal VulkanBuffer Resolve(BufferHandle buffer) => _buffers.Get(new PoolSlot(buffer.Index, buffer.Generation));

    /// <summary>
    /// Returns the native pipeline behind a live handle.
    /// </summary>
    internal VulkanPipeline Resolve(PipelineHandle pipeline) => _pipelines.Get(new PoolSlot(pipeline.Index, pipeline.Generation));

    /// <summary>
    /// Wraps a swapchain image in a texture handle with a color attachment view.
    /// </summary>
    internal TextureHandle AddSwapchainImage(VkImage image, TextureDesc desc)
    {
        NameObject(new VkDebugUtilsObjectNameInfoEXT { objectType = VkObjectType.Image, objectHandle = image.Handle }, "Swapchain image");
        var view = CreateImageView(image, desc.Format, VkImageViewType.Image2D, new SubresourceRange(0, 1));
        var slot = _textures.Add(new VulkanTexture(image, VmaAllocation.Null, [view], desc));
        return new TextureHandle(slot.Index, slot.Generation);
    }

    /// <summary>
    /// Removes a swapchain image's handle and destroys its view. The caller has waited for the device to idle.
    /// </summary>
    internal void RemoveSwapchainImage(TextureHandle texture)
    {
        var removed = _textures.Remove(new PoolSlot(texture.Index, texture.Generation));
        DestroyAttachmentViews(removed);
    }

    /// <summary>
    /// Makes the open frame's submission wait for a swapchain acquire and signal the present.
    /// </summary>
    internal void SetPresentation(VulkanPresentation presentation)
    {
        _presentation = presentation;
    }

    /// <summary>
    /// Records commands into a one-off command buffer, submits it, and waits for it to finish.
    /// </summary>
    internal void ExecuteImmediately(Action<VkCommandBuffer> record)
    {
        var pool = CreateCommandPool();
        try
        {
            var commands = AllocateCommandBuffer(pool);
            var beginInfo = new VkCommandBufferBeginInfo { flags = VkCommandBufferUsageFlags.OneTimeSubmit };
            ThrowOnFailure(_api.vkBeginCommandBuffer(commands, &beginInfo));
            record(commands);
            ThrowOnFailure(_api.vkEndCommandBuffer(commands));
            var commandInfo = new VkCommandBufferSubmitInfo { commandBuffer = commands };
            var submitInfo = new VkSubmitInfo2 { commandBufferInfoCount = 1, pCommandBufferInfos = &commandInfo };
            ThrowOnFailure(_api.vkQueueSubmit2(_queue, 1, &submitInfo, VkFence.Null));
            ThrowOnFailure(_api.vkQueueWaitIdle(_queue));
        }
        finally
        {
            _api.vkDestroyCommandPool(pool);
        }
    }

    /// <summary>
    /// Throws for an error result, logging a lost device first.
    /// </summary>
    /// <exception cref="VulkanResultException">The result is an error.</exception>
    internal void ThrowOnFailure(VkResult result)
    {
        if (result == VkResult.ErrorDeviceLost)
        {
            LogDeviceLost();
        }

        result.Check();
    }

    /// <summary>
    /// Names a native object for debuggers when debug utils is enabled.
    /// </summary>
    internal void NameObject(VkDebugUtilsObjectNameInfoEXT info, string name)
    {
        if (!DebugUtilsEnabled)
        {
            return;
        }

        fixed (byte* namePointer = NullTerminatedUtf8.Encode(name))
        {
            info.pObjectName = namePointer;
            _instanceApi.vkSetDebugUtilsObjectNameEXT(_device, &info).Check();
        }
    }

    [UnmanagedCallersOnly]
    private static uint OnDebugMessage(
        VkDebugUtilsMessageSeverityFlagsEXT severity,
        VkDebugUtilsMessageTypeFlagsEXT types,
        VkDebugUtilsMessengerCallbackDataEXT* data,
        void* userData)
    {
        if (GCHandle.FromIntPtr((nint)userData).Target is VulkanDevice device)
        {
            device.ReportDebugMessage(severity, NullTerminatedUtf8.Decode(data->pMessage));
        }

        return VK_FALSE;
    }

    private void ReportDebugMessage(VkDebugUtilsMessageSeverityFlagsEXT severity, string message)
    {
        if (severity.HasFlag(VkDebugUtilsMessageSeverityFlagsEXT.Error))
        {
            Diagnostics.RecordValidationError();
            LogValidationError(message);
            return;
        }

        LogValidationWarning(message);
    }

    private bool IsValidationLayerAvailable()
    {
        uint count = 0;
        vkEnumerateInstanceLayerProperties(&count, null).Check();
        var layers = new VkLayerProperties[count];
        fixed (VkLayerProperties* layersPointer = layers)
        {
            vkEnumerateInstanceLayerProperties(&count, layersPointer).Check();
        }

        var available = layers.Any(layer => NullTerminatedUtf8.Decode(layer.layerName) == ValidationLayer);
        if (!available)
        {
            LogValidationLayerMissing();
        }

        return available;
    }

    private VkInstance CreateInstance(IPresentationSurface? surface)
    {
        var extensions = new List<string>(surface?.VulkanInstanceExtensions ?? []);
        string[] layers = [];
        if (DebugUtilsEnabled)
        {
            extensions.Add(DebugUtilsExtension);
            layers = [ValidationLayer];
        }

        using var extensionNames = new VkStringArray(extensions);
        using var layerNames = new VkStringArray(layers);
        var applicationName = NullTerminatedUtf8.Encode("SharpCraft");
        fixed (byte* applicationNamePointer = applicationName)
        {
            var applicationInfo = new VkApplicationInfo
            {
                pApplicationName = applicationNamePointer,
                applicationVersion = new VkVersion(1, 0, 0),
                pEngineName = applicationNamePointer,
                engineVersion = new VkVersion(1, 0, 0),
                apiVersion = VkVersion.Version_1_3
            };
            var instanceInfo = new VkInstanceCreateInfo
            {
                pApplicationInfo = &applicationInfo,
                enabledLayerCount = layerNames.Length,
                ppEnabledLayerNames = layerNames,
                enabledExtensionCount = extensionNames.Length,
                ppEnabledExtensionNames = extensionNames
            };
            vkCreateInstance(&instanceInfo, null, out var instance).Check();
            return instance;
        }
    }

    private VkDebugUtilsMessengerEXT CreateMessenger()
    {
        var messengerInfo = new VkDebugUtilsMessengerCreateInfoEXT
        {
            messageSeverity = VkDebugUtilsMessageSeverityFlagsEXT.Error | VkDebugUtilsMessageSeverityFlagsEXT.Warning,
            messageType = VkDebugUtilsMessageTypeFlagsEXT.General | VkDebugUtilsMessageTypeFlagsEXT.Validation | VkDebugUtilsMessageTypeFlagsEXT.Performance,
            pfnUserCallback = &OnDebugMessage,
            pUserData = (void*)GCHandle.ToIntPtr(_self)
        };
        _instanceApi.vkCreateDebugUtilsMessengerEXT(&messengerInfo, null, out var messenger).Check();
        return messenger;
    }

    private VulkanAdapter SelectAdapter(GpuAdapterKind adapterKind)
    {
        uint count = 0;
        _instanceApi.vkEnumeratePhysicalDevices(&count, null).Check();
        var handles = new VkPhysicalDevice[count];
        fixed (VkPhysicalDevice* handlesPointer = handles)
        {
            _instanceApi.vkEnumeratePhysicalDevices(&count, handlesPointer).Check();
        }

        var adapters = handles
            .Select(handle => new VulkanAdapter(_instanceApi, handle))
            .ToList();
        var types = adapters
            .Select(adapter => adapter.Properties.deviceType)
            .ToList();
        var selected = adapters[PhysicalDeviceRanking.Select(types, adapterKind)];
        var missing = selected.FindMissingCapabilities(_surface);
        if (missing.Count > 0)
        {
            throw new GpuDeviceUnavailableException(GpuDeviceUnavailableReason.MissingCapabilities, missing);
        }

        return selected;
    }

    private VkDevice CreateLogicalDevice()
    {
        var priority = 1f;
        var queueInfo = new VkDeviceQueueCreateInfo
        {
            queueFamilyIndex = _queueFamily,
            queueCount = 1,
            pQueuePriorities = &priority
        };
        var mutable = new VkPhysicalDeviceMutableDescriptorTypeFeaturesEXT { mutableDescriptorType = true };
        var vulkan13 = new VkPhysicalDeviceVulkan13Features
        {
            pNext = &mutable,
            dynamicRendering = true,
            synchronization2 = true
        };
        var vulkan12 = new VkPhysicalDeviceVulkan12Features
        {
            pNext = &vulkan13,
            timelineSemaphore = true,
            scalarBlockLayout = true,
            runtimeDescriptorArray = true,
            descriptorBindingPartiallyBound = true,
            descriptorBindingSampledImageUpdateAfterBind = true,
            descriptorBindingStorageImageUpdateAfterBind = true,
            descriptorBindingStorageBufferUpdateAfterBind = true,
            shaderSampledImageArrayNonUniformIndexing = true,
            shaderStorageImageArrayNonUniformIndexing = true,
            shaderStorageBufferArrayNonUniformIndexing = true
        };
        var features = new VkPhysicalDeviceFeatures2 { pNext = &vulkan12 };
        features.features.samplerAnisotropy = true;
        features.features.depthClamp = true;
        features.features.shaderStorageImageReadWithoutFormat = true;
        features.features.shaderStorageImageWriteWithoutFormat = true;

        var extensions = new List<string> { VulkanAdapter.MutableDescriptorExtension };
        if (_surface.IsNotNull)
        {
            extensions.Add(VulkanAdapter.SwapchainExtension);
        }

        using var extensionNames = new VkStringArray(extensions);
        var deviceInfo = new VkDeviceCreateInfo
        {
            pNext = &features,
            queueCreateInfoCount = 1,
            pQueueCreateInfos = &queueInfo,
            enabledExtensionCount = extensionNames.Length,
            ppEnabledExtensionNames = extensionNames
        };
        _instanceApi.vkCreateDevice(_adapter.Handle, &deviceInfo, null, out var device).Check();
        return device;
    }

    private VmaAllocator CreateAllocator()
    {
        var allocatorInfo = new VmaAllocatorCreateInfo
        {
            instance = _instance,
            physicalDevice = _adapter.Handle,
            device = _device,
            vulkanApiVersion = VkVersion.Version_1_3
        };
        vmaCreateAllocator(in allocatorInfo, out var allocator).Check();
        return allocator;
    }

    private VkSemaphore CreateTimeline()
    {
        var typeInfo = new VkSemaphoreTypeCreateInfo { semaphoreType = VkSemaphoreType.Timeline, initialValue = 0 };
        var semaphoreInfo = new VkSemaphoreCreateInfo { pNext = &typeInfo };
        _api.vkCreateSemaphore(&semaphoreInfo, null, out var semaphore).Check();
        NameObject(new VkDebugUtilsObjectNameInfoEXT { objectType = VkObjectType.Semaphore, objectHandle = semaphore.Handle }, "Frame timeline");
        return semaphore;
    }

    private void CreateFrames()
    {
        for (var slot = 0; slot < FramesInFlight; slot++)
        {
            var pool = CreateCommandPool();
            var timestamps = new VulkanFrameTimestamps(CreateTimestampPool(slot));
            _frames.Add(new VulkanFrame(pool, new VulkanCommandList(this, AllocateCommandBuffer(pool), timestamps)));
        }
    }

    private VkQueryPool CreateTimestampPool(int slot)
    {
        var poolInfo = new VkQueryPoolCreateInfo { queryType = VkQueryType.Timestamp, queryCount = TimestampQueries.Capacity };
        ThrowOnFailure(_api.vkCreateQueryPool(&poolInfo, null, out var pool));
        NameObject(new VkDebugUtilsObjectNameInfoEXT { objectType = VkObjectType.QueryPool, objectHandle = pool.Handle }, $"Frame {slot} timestamp queries");
        return pool;
    }

    private void PublishTimestamps(VulkanFrameTimestamps timestamps)
    {
        if (timestamps.FrameNumber != 0)
        {
            fixed (ulong* values = _timestampValues)
            {
                foreach (var run in timestamps.Writes.FindRuns())
                {
                    ThrowOnFailure(_api.vkGetQueryPoolResults(
                        timestamps.Pool,
                        (uint)run.First,
                        (uint)run.Count,
                        (nuint)(run.Count * sizeof(ulong)),
                        values + run.First,
                        sizeof(ulong),
                        VkQueryResultFlags.Bit64));
                }
            }

            CompletedTimestamps = new GpuTimestamps(timestamps.FrameNumber, timestamps.Writes.Collect(_timestampValues, _timestampValidBits));
        }

        timestamps.Writes.Clear();
    }

    private VkCommandPool CreateCommandPool()
    {
        var poolInfo = new VkCommandPoolCreateInfo { flags = VkCommandPoolCreateFlags.Transient, queueFamilyIndex = _queueFamily };
        ThrowOnFailure(_api.vkCreateCommandPool(&poolInfo, null, out var pool));
        return pool;
    }

    private VkCommandBuffer AllocateCommandBuffer(VkCommandPool pool)
    {
        var allocateInfo = new VkCommandBufferAllocateInfo
        {
            commandPool = pool,
            level = VkCommandBufferLevel.Primary,
            commandBufferCount = 1
        };
        VkCommandBuffer commands;
        ThrowOnFailure(_api.vkAllocateCommandBuffers(&allocateInfo, &commands));
        return commands;
    }

    private BufferHandle CreateUploadRingBuffer()
    {
        var bufferInfo = new VkBufferCreateInfo
        {
            size = (ulong)(UploadSliceSize * FramesInFlight) + _bindingModel.ConstantBufferRange,
            usage = VkBufferUsageFlags.StorageBuffer | VkBufferUsageFlags.UniformBuffer | VkBufferUsageFlags.IndexBuffer | VkBufferUsageFlags.TransferSrc,
            sharingMode = VkSharingMode.Exclusive
        };
        var handle = AddBuffer(bufferInfo, MemoryKind.Upload);
        NameBuffer(handle, "Upload ring");
        return handle;
    }

    private void NameBuffer(BufferHandle buffer, string debugName)
    {
        NameObject(new VkDebugUtilsObjectNameInfoEXT { objectType = VkObjectType.Buffer, objectHandle = Resolve(buffer).Buffer.Handle }, debugName);
    }

    private BufferHandle AddBuffer(VkBufferCreateInfo bufferInfo, MemoryKind memory)
    {
        var allocationInfo = memory switch
        {
            MemoryKind.DeviceLocal => new VmaAllocationCreateInfo { usage = VmaMemoryUsage.Auto },
            MemoryKind.Upload => new VmaAllocationCreateInfo
            {
                usage = VmaMemoryUsage.Auto,
                flags = VmaAllocationCreateFlags.HostAccessSequentialWrite | VmaAllocationCreateFlags.Mapped,
                requiredFlags = VkMemoryPropertyFlags.HostCoherent
            },
            MemoryKind.Readback => new VmaAllocationCreateInfo
            {
                usage = VmaMemoryUsage.Auto,
                flags = VmaAllocationCreateFlags.HostAccessRandom | VmaAllocationCreateFlags.Mapped,
                requiredFlags = VkMemoryPropertyFlags.HostCoherent
            },
            _ => throw new ArgumentOutOfRangeException(nameof(memory), memory, null)
        };
        VkBuffer buffer;
        VmaAllocation allocation;
        VmaAllocationInfo allocationResult;
        vmaCreateBuffer(_allocator, &bufferInfo, &allocationInfo, &buffer, &allocation, &allocationResult).Check();
        var slot = _buffers.Add(new VulkanBuffer(buffer, allocation, (nint)allocationResult.pMappedData, (long)bufferInfo.size, memory));
        var handle = new BufferHandle(slot.Index, slot.Generation);
        _ownedBuffers.Add(handle);
        return handle;
    }

    private PipelineHandle AddPipeline(VulkanPipeline pipeline, string debugName)
    {
        NameObject(new VkDebugUtilsObjectNameInfoEXT { objectType = VkObjectType.Pipeline, objectHandle = pipeline.Pipeline.Handle }, debugName);
        var slot = _pipelines.Add(pipeline);
        var handle = new PipelineHandle(slot.Index, slot.Generation);
        _ownedPipelines.Add(handle);
        return handle;
    }

    private VkImageView CreateImageView(VkImage image, TextureViewDesc view) =>
        CreateImageView(
            image,
            view.Format,
            VulkanFormats.ToVk(view.Dimension),
            new SubresourceRange(view.MostDetailedMip, view.MipCount, view.FirstLayer, view.LayerCount));

    private VkImageView CreateImageView(VkImage image, Format format, VkImageViewType viewType, SubresourceRange range)
    {
        var viewInfo = new VkImageViewCreateInfo
        {
            image = image,
            viewType = viewType,
            format = VulkanFormats.ToVk(format),
            subresourceRange = new VkImageSubresourceRange(
                VulkanFormats.ToAspect(format),
                (uint)range.FirstMip,
                (uint)range.MipCount,
                (uint)range.FirstLayer,
                (uint)range.LayerCount)
        };
        _api.vkCreateImageView(&viewInfo, null, out var imageView).Check();
        return imageView;
    }

    private void DestroyAttachmentViews(VulkanTexture texture)
    {
        foreach (var view in texture.AttachmentViews)
        {
            _api.vkDestroyImageView(view);
        }
    }

    private void MakeWritesHostVisible(VkCommandBuffer commands)
    {
        var barrier = new VkMemoryBarrier2
        {
            srcStageMask = VkPipelineStageFlags2.AllCommands,
            srcAccessMask = VkAccessFlags2.MemoryWrite,
            dstStageMask = VkPipelineStageFlags2.Host,
            dstAccessMask = VkAccessFlags2.HostRead
        };
        var dependency = new VkDependencyInfo { memoryBarrierCount = 1, pMemoryBarriers = &barrier };
        _api.vkCmdPipelineBarrier2(commands, &dependency);
    }

    private void WaitForTimeline(ulong value)
    {
        var timeline = _timeline;
        var waitInfo = new VkSemaphoreWaitInfo
        {
            semaphoreCount = 1,
            pSemaphores = &timeline,
            pValues = &value
        };
        ThrowOnFailure(_api.vkWaitSemaphores(&waitInfo, ulong.MaxValue));
    }

    private ulong ReadTimeline()
    {
        ulong value;
        ThrowOnFailure(_api.vkGetSemaphoreCounterValue(_timeline, &value));
        return value;
    }

    private void RetireReleases(ulong completedValue)
    {
        foreach (var release in _releases.Retire(completedValue))
        {
            release();
        }
    }

    private void DestroyTexture(VulkanTexture texture)
    {
        DestroyAttachmentViews(texture);
        vmaDestroyImage(_allocator, texture.Image, texture.Allocation);
    }

    private void DestroyView(BindlessIndex index, VkImageView imageView)
    {
        if (imageView.IsNotNull)
        {
            _api.vkDestroyImageView(imageView);
        }

        _descriptors.Free(index);
    }

    private void DestroyNativeObjects()
    {
        if (_device.IsNotNull)
        {
            DestroyDeviceObjects();
            _api.vkDestroyDevice();
        }

        if (_surface.IsNotNull)
        {
            _instanceApi.vkDestroySurfaceKHR(_surface);
        }

        if (_messenger.IsNotNull)
        {
            _instanceApi.vkDestroyDebugUtilsMessengerEXT(_messenger);
        }

        if (_instance.IsNotNull)
        {
            _instanceApi.vkDestroyInstance();
        }

        _self.Free();
    }

    private void DestroyDeviceObjects()
    {
        RetireReleases(ulong.MaxValue);
        foreach (var (index, imageView) in _views)
        {
            DestroyView(index, imageView);
        }

        foreach (var texture in _ownedTextures)
        {
            DestroyTexture(Resolve(texture));
        }

        foreach (var buffer in _ownedBuffers.Select(Resolve))
        {
            vmaDestroyBuffer(_allocator, buffer.Buffer, buffer.Allocation);
        }

        foreach (var pipeline in _ownedPipelines.Select(Resolve))
        {
            _api.vkDestroyPipeline(pipeline.Pipeline);
        }

        foreach (var frame in _frames)
        {
            _api.vkDestroyCommandPool(frame.Pool);
            _api.vkDestroyQueryPool(frame.Commands.Timestamps.Pool);
        }

        if (_timeline.IsNotNull)
        {
            _api.vkDestroySemaphore(_timeline);
        }

        _bindingModel?.Destroy();
        if (_allocator.IsNotNull)
        {
            vmaDestroyAllocator(_allocator);
        }
    }
}
