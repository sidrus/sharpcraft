using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

/// <summary>
/// The pass constants of <c>StoreConstant.hlsl</c> with a one-byte value, so the struct is 5 bytes and not a whole number of dwords.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct PackedStoreConstantConstants(uint OutputIndex, byte Value);
