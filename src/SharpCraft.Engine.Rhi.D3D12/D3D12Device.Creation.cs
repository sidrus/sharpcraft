using Microsoft.Extensions.Logging;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using D3D12Api = Vortice.Direct3D12.D3D12;

namespace SharpCraft.Engine.Rhi.D3D12;

public sealed partial class D3D12Device
{
    private const uint AgilitySdkVersion = 619;
    private const string AgilitySdkPath = ".\\D3D12\\";

    /// <summary>
    /// Creates a Direct3D 12 device on the requested adapter.
    /// </summary>
    /// <param name="options">The adapter kind, validation switch, and presentation surface.</param>
    /// <param name="loggerFactory">Creates the device's logger.</param>
    /// <returns>The device.</returns>
    /// <exception cref="GpuDeviceUnavailableException">No adapter exists, the adapter lacks a required capability, or creation failed.</exception>
    public static D3D12Device Create(GpuDeviceOptions options, ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger<D3D12Device>();
        try
        {
            var native = CreateNative(options, logger);
            try
            {
                return new D3D12Device(native, logger);
            }
            catch (Exception)
            {
                native.Dispose();
                throw;
            }
        }
        catch (Exception exception) when (exception is not GpuDeviceUnavailableException)
        {
            LogCreationFailed(logger, exception);
            throw new GpuDeviceUnavailableException(GpuDeviceUnavailableReason.CreationFailed, []);
        }
    }

    private static D3D12NativeDevice CreateNative(GpuDeviceOptions options, ILogger logger)
    {
        var factory = DXGI.CreateDXGIFactory2<IDXGIFactory6>(false);
        try
        {
            var adapter = SelectAdapter(factory, options.Adapter)
                ?? throw new GpuDeviceUnavailableException(GpuDeviceUnavailableReason.NoAdapter, []);
            try
            {
                using var deviceFactory = CreateAgilityFactory(logger);
                if (options.EnableValidation)
                {
                    EnableDebugLayer(deviceFactory, logger);
                }

                using var device = CreateDevice(deviceFactory, adapter);
                var missing = D3D12Requirements.FindMissing(QuerySupport(device));
                if (missing.Count > 0)
                {
                    throw new GpuDeviceUnavailableException(GpuDeviceUnavailableReason.MissingCapabilities, missing.Select(requirement => requirement.ToString()).ToList());
                }

                LogDeviceCreated(logger, adapter.Description1.Description, deviceFactory is not null);
                return new D3D12NativeDevice(factory, adapter, device.QueryInterface<ID3D12Device10>(), options);
            }
            catch (Exception)
            {
                adapter.Dispose();
                throw;
            }
        }
        catch (Exception)
        {
            factory.Dispose();
            throw;
        }
    }

    private static IDXGIAdapter1? SelectAdapter(IDXGIFactory6 factory, GpuAdapterKind kind)
    {
        if (kind == GpuAdapterKind.Software)
        {
            return factory.EnumWarpAdapter(out IDXGIAdapter1? warp).Success ? warp : null;
        }

        var index = 0u;
        while (factory.EnumAdapterByGpuPreference(index++, GpuPreference.HighPerformance, out IDXGIAdapter1? adapter).Success && adapter is not null)
        {
            if ((adapter.Description1.Flags & AdapterFlags.Software) == 0)
            {
                return adapter;
            }

            adapter.Dispose();
        }

        return null;
    }

    private static ID3D12DeviceFactory? CreateAgilityFactory(ILogger logger)
    {
        var result = D3D12Api.D3D12GetInterface(D3D12Api.D3D12SDKConfigurationClsId, out ID3D12SDKConfiguration1? configuration);
        if (result.Failure || configuration is null)
        {
            LogAgilityUnavailable(logger, result.Code);
            return null;
        }

        using (configuration)
        {
            result = configuration.CreateDeviceFactory(AgilitySdkVersion, AgilitySdkPath, out ID3D12DeviceFactory? factory);
            if (result.Failure || factory is null)
            {
                LogAgilityUnavailable(logger, result.Code);
                return null;
            }

            factory.Flags = DeviceFactoryFlags.DisallowStoringNewDeviceAsSingleton;
            return factory;
        }
    }

    private static void EnableDebugLayer(ID3D12DeviceFactory? factory, ILogger logger)
    {
        ID3D12Debug? debug;
        var result = factory is null
            ? D3D12Api.D3D12GetDebugInterface(out debug)
            : factory.GetConfigurationInterface(D3D12Api.D3D12DebugClsId, out debug);
        if (result.Failure || debug is null)
        {
            LogDebugLayerUnavailable(logger, result.Code);
            return;
        }

        using (debug)
        {
            debug.EnableDebugLayer();
        }
    }

    private static ID3D12Device CreateDevice(ID3D12DeviceFactory? factory, IDXGIAdapter1 adapter)
    {
        ID3D12Device? device;
        var result = factory is null
            ? D3D12Api.D3D12CreateDevice(adapter, FeatureLevel.Level_11_0, out device)
            : factory.CreateDevice(adapter, FeatureLevel.Level_11_0, out device);
        result.CheckError();
        return device ?? throw new InvalidOperationException("D3D12CreateDevice succeeded without returning a device.");
    }

    private static D3D12FeatureSupport QuerySupport(ID3D12Device device) => new(
        device.CheckMaxSupportedFeatureLevel(),
        device.CheckHighestShaderModel(ShaderModel.Model6_6),
        device.Options.ResourceBindingTier,
        device.Options12.EnhancedBarriersSupported);
}
