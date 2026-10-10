#include "Common/Bindless.hlsli"

struct TriangleConstants
{
    float4 Color;
    float2 A;
    float2 B;
    float2 C;
};

PASS_CONSTANTS(TriangleConstants, Constants);

float4 VSMain(uint vertexId : SV_VertexID) : SV_Position
{
    float2 positions[3] = { Constants.A, Constants.B, Constants.C };
    return float4(positions[vertexId], 0.0f, 1.0f);
}

float4 PSMain() : SV_Target
{
    return Constants.Color;
}
