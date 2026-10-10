using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The constant buffer of <c>ParallaxProbe.hlsl</c>. The world position and uv are linear functions of <c>SV_Position</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct ParallaxProbeConstants(
    Vector3 PositionOrigin,
    float Depth,
    Vector3 PositionPerPixelX,
    uint HeightIndex,
    Vector3 PositionPerPixelY,
    float Layer,
    Vector3 Normal,
    uint MinSteps,
    Vector3 ViewTangent,
    uint MaxSteps,
    Vector2 UvOrigin,
    Vector2 UvPerPixelX,
    Vector2 UvPerPixelY);
