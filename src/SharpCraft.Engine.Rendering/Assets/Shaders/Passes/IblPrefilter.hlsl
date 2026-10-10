#include "Common/Bindless.hlsli"
#include "Common/Ibl.hlsli"
#include "Shared/IblPrefilterConstants.hlsli"

PASS_CONSTANTS(IblPrefilterConstants, g_Prefilter);

static const uint PrefilterSampleCount = 256;

[numthreads(8, 8, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= g_Prefilter.Size || id.y >= g_Prefilter.Size)
    {
        return;
    }

    TextureCube<float4> environment = ResourceDescriptorHeap[g_Prefilter.SourceIndex];
    SamplerState trilinearClamp = SamplerDescriptorHeap[SamplerTrilinearClamp];

    float roughness = g_Prefilter.Roughness;
    float2 uv = (float2(id.xy) + 0.5) / float(g_Prefilter.Size);
    float3 n = CubeDirection(id.z, uv);
    float3 v = n;

    float3 prefilteredColor = float3(0.0, 0.0, 0.0);
    float totalWeight = 0.0;

    [loop]
    for (uint i = 0; i < PrefilterSampleCount; i++)
    {
        float2 xi = Hammersley(i, PrefilterSampleCount);
        float3 h = ImportanceSampleGgx(xi, n, roughness);
        float3 l = normalize(2.0 * dot(v, h) * h - v);

        float nDotL = max(dot(n, l), 0.0);
        if (nDotL > 0.0)
        {
            float nDotH = max(dot(n, h), 0.0);
            float hDotV = max(dot(h, v), 0.0);
            float a = roughness * roughness;
            float d = (a * a) / max(PI * pow(nDotH * nDotH * (a * a - 1.0) + 1.0, 2.0), 1e-7);
            float pdf = (d * nDotH / (4.0 * hDotV)) + 0.0001;

            float texelSolidAngle = 4.0 * PI / (6.0 * g_Prefilter.SourceResolution * g_Prefilter.SourceResolution);
            float sampleSolidAngle = 1.0 / (float(PrefilterSampleCount) * pdf + 0.0001);
            float mipLevel = roughness == 0.0 ? 0.0 : 0.5 * log2(sampleSolidAngle / texelSolidAngle);

            prefilteredColor += environment.SampleLevel(trilinearClamp, l, mipLevel).rgb * nDotL;
            totalWeight += nDotL;
        }
    }

    prefilteredColor = prefilteredColor / max(totalWeight, 0.0001);

    RWTexture2DArray<float4> output = ResourceDescriptorHeap[g_Prefilter.OutputIndex];
    output[id] = float4(prefilteredColor, 1.0);
}
