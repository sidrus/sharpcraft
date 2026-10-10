using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>Penumbra.hlsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct PenumbraConstants(float DepthDelta, float DepthRange, float PenumbraScale, float TexelSize, uint OutputIndex);
