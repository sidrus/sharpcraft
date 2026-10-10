using Microsoft.Extensions.Logging;
using SharpCraft.Engine.Rhi;
using SharpCraft.Engine.Rhi.D3D12;
using SharpCraft.Engine.Rhi.Vulkan;
using Xunit.Abstractions;

namespace SharpCraft.Rendering.TestSupport;

/// <summary>
/// Creates one headless, validated device per backend on first use and shares it across a GPU test collection.
/// </summary>
public sealed class GpuDeviceFixture : IDisposable
{
    private const string DeviceVariable = "SHARPCRAFT_GPU_DEVICE";
    private const string DriverFilesVariable = "VK_ADD_DRIVER_FILES";
    private const string LavapipeManifest = "lvp_icd.json";

    private readonly ILoggerFactory _loggerFactory;
    private readonly GpuDeviceSelection _selection;
    private readonly GpuAdapterKind _adapter;
    private readonly Lazy<IGpuDevice> _d3d12;
    private readonly Lazy<IGpuDevice> _vulkan;

    /// <summary>
    /// Reads <c>SHARPCRAFT_GPU_DEVICE</c> and prepares the devices without creating them.
    /// </summary>
    /// <param name="messageSink">Receives the devices' log output, including validation messages.</param>
    public GpuDeviceFixture(IMessageSink messageSink)
    {
        _loggerFactory = LoggerFactory.Create(builder => builder
            .SetMinimumLevel(LogLevel.Information)
            .AddProvider(new MessageSinkLoggerProvider(messageSink)));
        _selection = new GpuDeviceSelection(_loggerFactory.CreateLogger<GpuDeviceSelection>());
        _adapter = GpuDeviceSelection.ParseAdapter(Environment.GetEnvironmentVariable(DeviceVariable));
        _d3d12 = new Lazy<IGpuDevice>(CreateD3D12, LazyThreadSafetyMode.ExecutionAndPublication);
        _vulkan = new Lazy<IGpuDevice>(CreateVulkan, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>
    /// Returns the backend's device, creating it on first use.
    /// </summary>
    /// <param name="backend">The backend.</param>
    /// <returns>The device.</returns>
    /// <exception cref="GpuDeviceUnavailableException">The backend's device cannot be created.</exception>
    public IGpuDevice GetDevice(GpuBackend backend) => backend switch
    {
        GpuBackend.D3D12 => _d3d12.Value,
        GpuBackend.Vulkan => _vulkan.Value,
        _ => throw new ArgumentOutOfRangeException(nameof(backend), backend, null)
    };

    /// <inheritdoc />
    public void Dispose()
    {
        DisposeCreated(_d3d12);
        DisposeCreated(_vulkan);
        _loggerFactory.Dispose();
    }

    private static void DisposeCreated(Lazy<IGpuDevice> device)
    {
        if (device.IsValueCreated)
        {
            device.Value.Dispose();
        }
    }

    private static string FindLavapipeManifest()
    {
        var runtime = OperatingSystem.IsWindows() ? "win-x64" : "linux-x64";
        return Path.Combine(AppContext.BaseDirectory, "runtimes", runtime, "native", LavapipeManifest);
    }

    private IGpuDevice CreateD3D12() =>
        _selection.Create(_adapter, adapter => D3D12Device.Create(new GpuDeviceOptions(adapter, true, null), _loggerFactory));

    private IGpuDevice CreateVulkan()
    {
        Environment.SetEnvironmentVariable(DriverFilesVariable, FindLavapipeManifest());
        return _selection.Create(_adapter, adapter => VulkanDevice.Create(new GpuDeviceOptions(adapter, true, null), _loggerFactory));
    }
}
