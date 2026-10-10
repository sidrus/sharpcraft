#pragma once

struct FrameConstants
{
    float4x4 ViewProjection;
    float4x4 InverseViewProjection;
    float4x4 View;
    float3 CameraPosition;
    float Time;
    float3 SunDirection;
    float SunIlluminance;
    float3 SunColor;
    float PreExposure;
    float2 ScreenSize;
    float2 InverseScreenSize;
    float4x4 ShadowMatrix0;
    float4x4 ShadowMatrix1;
    float4x4 ShadowMatrix2;
    float4x4 ShadowMatrix3;
    float4 CascadeSplits;
    float4 PenumbraScales;
    float4 DepthRanges;
    uint ShadowMapIndex;
    uint CascadeCount;
    float ShadowMapTexelSize;
    uint LightingFlags;
    uint IrradianceIndex;
    uint PrefilterIndex;
    uint DfgIndex;
    float PrefilterMaxMip;
    uint ClusterLightsIndex;
    uint ClusterLightsByteOffset;
    uint ClusterCountsIndex;
    uint ClusterIndicesIndex;
    float IblExposureScale;
};
