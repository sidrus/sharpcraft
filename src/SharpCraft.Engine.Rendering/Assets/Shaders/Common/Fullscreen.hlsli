#pragma once

struct FullscreenVaryings
{
    float4 Position : SV_Position;
    float2 Uv : TEXCOORD0;
    float2 Ndc : TEXCOORD1;
};
