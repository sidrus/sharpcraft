using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>LabPbrDecode.hlsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct LabPbrDecodeConstants(
    Vector4 NormalTexel,
    Vector4 SpecularTexel,
    Vector3 Albedo,
    uint OutputIndex);
