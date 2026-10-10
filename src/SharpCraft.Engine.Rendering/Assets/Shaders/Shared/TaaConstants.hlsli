#pragma once

struct TaaConstants
{
    float4x4 InverseViewProjection;
    float4x4 PreviousViewProjection;
    uint CurrentIndex;
    uint HistoryIndex;
    uint DepthIndex;
    uint HistoryValid;
    float2 TexelSize;
    float BlendFactor;
    float HistoryScale;
};
