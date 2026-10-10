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
};
