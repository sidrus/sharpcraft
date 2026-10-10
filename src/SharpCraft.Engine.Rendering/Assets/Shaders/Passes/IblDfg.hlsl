#include "Common/Bindless.hlsli"
#include "Common/Ibl.hlsli"
#include "Shared/IblDfgConstants.hlsli"

PASS_CONSTANTS(IblDfgConstants, g_Dfg);

static const uint DfgSampleCount = 1024;

float2 IntegrateBrdf(float nDotV, float roughness)
{
    float3 v = float3(sqrt(1.0 - nDotV * nDotV), 0.0, nDotV);
    float3 n = float3(0.0, 0.0, 1.0);

    float a = 0.0;
    float b = 0.0;

    [loop]
    for (uint i = 0; i < DfgSampleCount; i++)
    {
        float2 xi = Hammersley(i, DfgSampleCount);
        float3 h = ImportanceSampleGgx(xi, n, roughness);
        float3 l = normalize(2.0 * dot(v, h) * h - v);

        float nDotL = max(l.z, 0.0);
        float nDotH = max(h.z, 0.0);
        float vDotH = max(dot(v, h), 0.0);

        if (nDotL > 0.0)
        {
            float g = GeometrySmithIbl(nDotV, nDotL, roughness);
            float gVis = (g * vDotH) / max(nDotH * nDotV, 1e-5);
            float fc = pow(1.0 - vDotH, 5.0);

            a += (1.0 - fc) * gVis;
            b += fc * gVis;
        }
    }

    return float2(a, b) / float(DfgSampleCount);
}

[numthreads(8, 8, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= g_Dfg.Size || id.y >= g_Dfg.Size)
    {
        return;
    }

    float2 uv = (float2(id.xy) + 0.5) / float(g_Dfg.Size);

    RWTexture2D<float4> output = ResourceDescriptorHeap[g_Dfg.OutputIndex];
    output[id.xy] = float4(IntegrateBrdf(max(uv.x, 1e-3), uv.y), 0.0, 1.0);
}
