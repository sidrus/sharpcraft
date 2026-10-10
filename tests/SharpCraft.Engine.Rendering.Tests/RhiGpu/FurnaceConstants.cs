using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>Furnace.hlsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct FurnaceConstants(
    Vector3 Albedo,
    float Metallic,
    float Roughness,
    uint IrradianceIndex,
    uint PrefilterIndex,
    uint DfgIndex,
    uint OutputIndex);
