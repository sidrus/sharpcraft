#include "Common/Bindless.hlsli"

struct GraphProbeConstants
{
    float4 Color;
    uint SourceIndex;
    float Depth;
};

PASS_CONSTANTS(GraphProbeConstants, Constants);

float4 VSMain(uint vertexId : SV_VertexID) : SV_Position
{
    float2 uv = float2((vertexId << 1) & 2, vertexId & 2);
    return float4(uv * 2.0f - 1.0f, Constants.Depth, 1.0f);
}

float4 PSFill() : SV_Target
{
    return Constants.Color;
}

float4 PSSample(float4 position : SV_Position) : SV_Target
{
    Texture2D<float4> source = ResourceDescriptorHeap[Constants.SourceIndex];
    return source.Load(int3(position.xy, 0));
}
