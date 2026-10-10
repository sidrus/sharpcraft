#include "Passes/Sun.hlsl"

SunVaryings VSDiskCenter(uint vertexId : SV_VertexID)
{
    float2 corner = float2((vertexId << 1) & 2, vertexId & 2);

    SunVaryings output;
    output.Position = float4(corner * 2.0 - 1.0, 0.0, 1.0);
    output.TexCoord = corner;
    output.WorldDir = float3(0.0, 1.0, 0.0);
    return output;
}
