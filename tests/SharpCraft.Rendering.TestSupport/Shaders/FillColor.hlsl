#include "Common/Bindless.hlsli"

struct FillColorConstants
{
    float4 Color;
};

PASS_CONSTANTS(FillColorConstants, Constants);

float4 VSMain(uint vertexId : SV_VertexID) : SV_Position
{
    float2 uv = float2((vertexId << 1) & 2, vertexId & 2);
    return float4(uv * 2.0f - 1.0f, 0.0f, 1.0f);
}

float4 PSMain() : SV_Target
{
    return Constants.Color;
}
