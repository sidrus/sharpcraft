#include "Common/Bindless.hlsli"
#include "Shared/ExposureAverageConstants.hlsli"

PASS_CONSTANTS(ExposureAverageConstants, g_Average);

static const uint HistogramBinCount = 256;

groupshared float s_WeightedBins[HistogramBinCount];
groupshared float s_Weights[HistogramBinCount];

[numthreads(256, 1, 1)]
void CSMain(uint groupIndex : SV_GroupIndex)
{
    RWByteAddressBuffer histogram = ResourceDescriptorHeap[g_Average.HistogramIndex];
    float weight = groupIndex == 0 ? 0.0 : float(histogram.Load(groupIndex * 4));
    histogram.Store(groupIndex * 4, 0);

    s_WeightedBins[groupIndex] = weight * float(groupIndex);
    s_Weights[groupIndex] = weight;
    GroupMemoryBarrierWithGroupSync();

    [unroll]
    for (uint cutoff = HistogramBinCount / 2; cutoff > 0; cutoff >>= 1)
    {
        if (groupIndex < cutoff)
        {
            s_WeightedBins[groupIndex] += s_WeightedBins[groupIndex + cutoff];
            s_Weights[groupIndex] += s_Weights[groupIndex + cutoff];
        }

        GroupMemoryBarrierWithGroupSync();
    }

    if (groupIndex == 0)
    {
        float logAverage = s_WeightedBins[0] / max(s_Weights[0], 1.0) - 1.0;
        float luminance = exp2(logAverage / 254.0 * g_Average.LogLuminanceRange + g_Average.MinLogLuminance);
        float absoluteLuminance = max(luminance * g_Average.InversePreExposure, 1e-9);
        float ev100 = clamp(log2(absoluteLuminance * 100.0 / 12.5), g_Average.MinEv100, g_Average.MaxEv100);
        float targetGain = (0.65 * 100.0) / (78.0 * exp2(ev100)) * g_Average.InversePreExposure;

        RWByteAddressBuffer exposure = ResourceDescriptorHeap[g_Average.ExposureIndex];
        float previousGain = asfloat(exposure.Load(0));
        if (previousGain <= 0.0)
        {
            previousGain = targetGain;
        }

        exposure.Store(0, asuint(exp2(lerp(log2(previousGain), log2(targetGain), g_Average.TimeCoefficient))));
    }
}
