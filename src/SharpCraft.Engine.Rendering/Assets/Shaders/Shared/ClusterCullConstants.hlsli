#pragma once

struct ClusterCullConstants
{
    float4x4 View;
    float2 TanHalfFov;
    uint LightsIndex;
    uint LightsByteOffset;
    uint LightCount;
    uint CountsIndex;
    uint IndicesIndex;
};
