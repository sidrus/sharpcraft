using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

/// <summary>
/// The pass constants of <c>ReadBuffer.hlsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct ReadBufferConstants(uint SourceIndex, uint OutputIndex, uint Count);
