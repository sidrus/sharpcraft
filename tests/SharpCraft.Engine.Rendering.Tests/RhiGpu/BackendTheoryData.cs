using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Builds theory data that runs every value on both backends.
/// </summary>
public static class BackendTheoryData
{
    private static readonly GpuBackend[] _backends = [GpuBackend.D3D12, GpuBackend.Vulkan];

    /// <summary>
    /// Returns one row for every backend and value.
    /// </summary>
    /// <param name="values">The values.</param>
    /// <returns>The rows.</returns>
    public static TheoryData<GpuBackend, float> CrossWith(IEnumerable<float> values)
    {
        var data = new TheoryData<GpuBackend, float>();
        foreach (var backend in _backends)
        {
            foreach (var value in values)
            {
                data.Add(backend, value);
            }
        }

        return data;
    }
}
