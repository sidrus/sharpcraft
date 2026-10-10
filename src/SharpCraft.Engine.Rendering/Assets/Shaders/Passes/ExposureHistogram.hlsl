#include "Common/Bindless.hlsli"
#include "Shared/ExposureHistogramConstants.hlsli"

PASS_CONSTANTS(ExposureHistogramConstants, g_Histogram);

static const uint HistogramBinCount = 256;
static const float NearBlackLuminance = 0.005;

groupshared uint s_Bins[HistogramBinCount];

uint LuminanceToBin(float3 color)
{
    float luminance = dot(color, float3(0.2126, 0.7152, 0.0722));
    if (luminance < NearBlackLuminance)
    {
        return 0;
    }

    float logLuminance = saturate((log2(luminance) - g_Histogram.MinLogLuminance) * g_Histogram.InverseLogLuminanceRange);
    return uint(logLuminance * 254.0 + 1.0);
}

[numthreads(16, 16, 1)]
void CSMain(uint3 threadId : SV_DispatchThreadID, uint groupIndex : SV_GroupIndex)
{
    s_Bins[groupIndex] = 0;
    GroupMemoryBarrierWithGroupSync();

    if (threadId.x < g_Histogram.Width && threadId.y < g_Histogram.Height)
    {
        Texture2D<float4> scene = ResourceDescriptorHeap[g_Histogram.SceneIndex];
        uint bin = LuminanceToBin(scene.Load(int3(threadId.xy, 0)).rgb);
        float2 uv = (float2(threadId.xy) + 0.5) / float2(g_Histogram.Width, g_Histogram.Height);
        float weight = lerp(1.0, 0.35, smoothstep(0.15, 0.75, length(uv - 0.5)));
        InterlockedAdd(s_Bins[bin], uint(weight * 16.0 + 0.5));
    }

    GroupMemoryBarrierWithGroupSync();

    RWByteAddressBuffer histogram = ResourceDescriptorHeap[g_Histogram.HistogramIndex];
    histogram.InterlockedAdd(groupIndex * 4, s_Bins[groupIndex]);
}
