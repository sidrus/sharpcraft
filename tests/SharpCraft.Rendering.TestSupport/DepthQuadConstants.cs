using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Rendering.TestSupport;

/// <summary>
/// The pass constants of <c>DepthQuad.hlsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct DepthQuadConstants(Vector4 Color, float Depth);
