using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The constant buffer of <c>SkyVisibilityProbe.hlsl</c>. <c>CSTrace</c> traces from <see cref="Position"/> along <see cref="Direction"/>,
/// and <c>CSVisibility</c> evaluates at <see cref="Position"/> with <see cref="Direction"/> as the normal.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct SkyVisibilityProbeConstants(
    Vector4 Level0,
    Vector4 Level1,
    Vector4 Level2,
    Vector3 Position,
    uint BufferIndex,
    Vector3 Direction,
    uint LevelCount,
    uint PixelX,
    uint PixelY,
    uint FrameIndex,
    uint OutputIndex);
