#include "Common/Fullscreen.hlsli"
#include "Common/Screen.hlsli"

FullscreenVaryings VSMain(uint vertexId : SV_VertexID)
{
    float2 uv = float2((vertexId << 1) & 2, vertexId & 2);
    float2 ndc = ScreenUvToNdc(uv);

    FullscreenVaryings output;
    output.Position = float4(ndc, 0.0, 1.0);
    output.Uv = uv;
    output.Ndc = ndc;
    return output;
}
