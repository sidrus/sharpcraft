using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>ClusterMath.hlsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct ClusterMathConstants(
    Vector2 Pixel,
    Vector2 ScreenSize,
    Vector2 TanHalfFov,
    float ViewZ,
    uint Cluster,
    uint OutputIndex);
