using Vortice.Direct3D12;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// A device buffer and its persistent mapping, when it lives in upload or readback memory.
/// </summary>
/// <param name="Resource">The native resource.</param>
/// <param name="Desc">The description it was created from.</param>
/// <param name="MappedAddress">The persistently mapped address, or zero for device-local memory.</param>
internal sealed record D3D12Buffer(ID3D12Resource Resource, BufferDesc Desc, nint MappedAddress);
