using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

/// <summary>
/// The pass constants of <c>SampleTexture.hlsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct SampleTextureConstants(uint SourceIndex, uint SamplerIndex, uint OutputIndex, uint ProbeBufferIndex, uint ProbeByteOffset, uint ProbeCount);
