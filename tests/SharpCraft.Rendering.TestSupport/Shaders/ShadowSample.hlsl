#include "Common/Bindless.hlsli"
#include "Common/Shadows.hlsli"

struct ShadowSampleConstants
{
    float4x4 LightSpace;
    float3 Center;
    uint Layer;
    float3 Normal;
    float PenumbraScale;
    float3 LightDir;
    float DepthRange;
    float TexelSize;
    float GridSpacing;
    uint GridCount;
    uint MapIndex;
};

struct ShadowSampleOutput
{
    uint OutputIndex;
};

PASS_CONSTANTS(ShadowSampleOutput, g_Output);
CONSTANT_BUFFER(ShadowSampleConstants, g_Sample);

[numthreads(1, 1, 1)]
void CSMain()
{
    Texture2DArray<float> map = ResourceDescriptorHeap[g_Sample.MapIndex];
    float halfExtent = 0.5 * float(g_Sample.GridCount - 1) * g_Sample.GridSpacing;
    float lowest = 1.0;
    float highest = 0.0;
    float sum = 0.0;

    for (uint row = 0; row < g_Sample.GridCount; row++)
    {
        for (uint column = 0; column < g_Sample.GridCount; column++)
        {
            float3 offset = float3(float(column) * g_Sample.GridSpacing - halfExtent, 0.0, float(row) * g_Sample.GridSpacing - halfExtent);
            float4 lightSpace = mul(float4(g_Sample.Center + offset, 1.0), g_Sample.LightSpace);
            float shadow = CalcShadowCsm(map, lightSpace, g_Sample.Layer, g_Sample.Normal, g_Sample.LightDir, g_Sample.PenumbraScale, g_Sample.DepthRange, g_Sample.TexelSize);
            lowest = min(lowest, shadow);
            highest = max(highest, shadow);
            sum += shadow;
        }
    }

    RWByteAddressBuffer output = ResourceDescriptorHeap[g_Output.OutputIndex];
    output.Store4(0, asuint(float4(lowest, highest, sum / float(g_Sample.GridCount * g_Sample.GridCount), 0.0)));
}
