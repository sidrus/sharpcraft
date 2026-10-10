namespace SharpCraft.Engine.Rhi;

/// <summary>
/// What the created device reports about its adapter.
/// </summary>
/// <param name="AdapterName">The adapter's name.</param>
/// <param name="Backend">The native API.</param>
/// <param name="IsSoftware">Whether the adapter is a CPU rasterizer.</param>
/// <param name="MaxAnisotropy">The highest supported anisotropic filtering level.</param>
/// <param name="TimestampPeriodNanoseconds">The duration of one timestamp tick.</param>
public sealed record GpuCapabilities(string AdapterName, GpuBackend Backend, bool IsSoftware, int MaxAnisotropy, double TimestampPeriodNanoseconds);
