using Vortice.Direct3D12;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// A native descriptor heap whose indices are handed out by a <see cref="DescriptorAllocator"/>.
/// </summary>
internal sealed class D3D12DescriptorHeap : IDisposable
{
    private readonly DescriptorAllocator _allocator;
    private readonly CpuDescriptorHandle _cpuStart;
    private readonly uint _increment;

    /// <summary>
    /// Creates a heap of <paramref name="description"/>'s type and size.
    /// </summary>
    public D3D12DescriptorHeap(ID3D12Device device, DescriptorHeapDescription description)
    {
        Heap = device.CreateDescriptorHeap(description);
        _allocator = new DescriptorAllocator((int)description.DescriptorCount);
        _cpuStart = Heap.GetCPUDescriptorHandleForHeapStart();
        _increment = device.GetDescriptorHandleIncrementSize(description.Type);
    }

    /// <summary>
    /// The native heap.
    /// </summary>
    public ID3D12DescriptorHeap Heap { get; }

    /// <summary>
    /// Reserves a heap index.
    /// </summary>
    public BindlessIndex Allocate() => _allocator.Allocate();

    /// <summary>
    /// Returns a heap index for reuse.
    /// </summary>
    public void Free(BindlessIndex index) => _allocator.Free(index);

    /// <summary>
    /// Returns the CPU handle of a heap index.
    /// </summary>
    public CpuDescriptorHandle GetCpuHandle(BindlessIndex index) => new(_cpuStart, (int)index.Value, _increment);

    /// <inheritdoc />
    public void Dispose() => Heap.Dispose();
}
