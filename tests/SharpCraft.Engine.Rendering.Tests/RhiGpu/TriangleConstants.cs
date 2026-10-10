using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>Triangle.hlsl</c>, the color and the NDC positions of vertices 0, 1, and 2.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct TriangleConstants(Vector4 Color, Vector2 A, Vector2 B, Vector2 C);
