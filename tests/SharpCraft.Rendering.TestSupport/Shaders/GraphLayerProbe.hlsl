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

void PSDepth()
{
}

float4 PSSampleLayers(float4 position : SV_Position) : SV_Target
{
    Texture2DArray<float> source = ResourceDescriptorHeap[Constants.SourceIndex];
    return float4(source.Load(int4(0, 0, int(position.x), 0)), 0.0f, 0.0f, 1.0f);
}
