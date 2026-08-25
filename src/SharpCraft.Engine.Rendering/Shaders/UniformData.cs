using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Shaders;

[StructLayout(LayoutKind.Sequential)]
public struct SceneData
{
    public Matrix4x4 ViewProjection;
    public Vector4 ViewPos;
    public Vector4 FogColor;
    public float FogNear;
    public float FogFar;
    public float Exposure;
    public float Gamma;
    // Appended for clustered shading (research §2): lets the forward pass reconstruct a reversed-Z
    // agnostic view-space Z for cluster selection. Offset is past the original members, so shaders
    // that don't declare it are unaffected.
    public Matrix4x4 View;
}

[StructLayout(LayoutKind.Sequential)]
public struct DirLightData
{
    public Vector4 Direction;
    public Vector4 Color;
}

[StructLayout(LayoutKind.Sequential)]
public struct LightingData
{
    public Matrix4x4 LightSpaceMatrix;
    public DirLightData DirLight;
}

/// <summary>
/// Cascaded shadow map data (research §8), UBO binding 2. Up to 4 cascades; <see cref="SplitDepths"/>
/// holds each cascade's far view-space distance (x..w) for cascade selection, <see cref="Params"/>
/// packs (cascadeCount, shadowMapSize, _, _), and <see cref="PenumbraScales"/> with
/// <see cref="DepthRanges"/> carry the per-cascade terms of the sun's penumbra width.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct CsmData
{
    public const int MaxCascades = 4;

    public Matrix4x4 LightSpaceMatrix0;
    public Matrix4x4 LightSpaceMatrix1;
    public Matrix4x4 LightSpaceMatrix2;
    public Matrix4x4 LightSpaceMatrix3;
    public Vector4 SplitDepths;
    public Vector4 Params;
    public Vector4 PenumbraScales;
    public Vector4 DepthRanges;
}