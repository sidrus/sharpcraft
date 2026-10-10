using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Runs the rendering tests that use RHI devices one at a time over the shared devices.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class RenderingGpuCollection : ICollectionFixture<GpuDeviceFixture>
{
    /// <summary>
    /// The collection name the RHI GPU test classes join.
    /// </summary>
    public const string Name = "rendering-gpu";
}
