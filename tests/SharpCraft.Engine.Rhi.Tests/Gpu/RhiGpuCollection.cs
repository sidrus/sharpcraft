using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

/// <summary>
/// Runs the device-level GPU tests one at a time over the shared devices.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class RhiGpuCollection : ICollectionFixture<GpuDeviceFixture>
{
    /// <summary>
    /// The collection name the GPU test classes join.
    /// </summary>
    public const string Name = "rhi-gpu";
}
