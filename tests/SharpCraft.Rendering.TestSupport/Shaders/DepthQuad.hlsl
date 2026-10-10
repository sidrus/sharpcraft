#include "Common/Bindless.hlsli"

struct DepthQuadConstants
{
    float4 Color;
    float Depth;
};

PASS_CONSTANTS(DepthQuadConstants, Constants);

float4 VSMain(uint vertexId : SV_VertexID) : SV_Position
{
    float2 uv = float2((vertexId << 1) & 2, vertexId & 2);
    return float4(uv * 2.0f - 1.0f, Constants.Depth, 1.0f);
}

float4 PSMain() : SV_Target
{
    return Constants.Color;
}
