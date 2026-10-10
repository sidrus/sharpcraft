namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Options for creating a device.
/// </summary>
/// <param name="Adapter">The kind of adapter to create the device on.</param>
/// <param name="EnableValidation">Whether to enable the debug layer or validation layer.</param>
/// <param name="Surface">The window to present to, or <see langword="null"/> for a headless device.</param>
public sealed record GpuDeviceOptions(GpuAdapterKind Adapter, bool EnableValidation, IPresentationSurface? Surface);
