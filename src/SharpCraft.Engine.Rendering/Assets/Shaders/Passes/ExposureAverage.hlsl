#include "Common/Bindless.hlsli"
#include "Shared/ExposureAverageConstants.hlsli"

PASS_CONSTANTS(ExposureAverageConstants, g_Average);

static const uint HistogramBinCount = 256;

groupshared float s_Prefix[HistogramBinCount];
groupshared float s_WeightedBins[HistogramBinCount];
groupshared float s_Weights[HistogramBinCount];

[numthreads(256, 1, 1)]
void CSMain(uint groupIndex : SV_GroupIndex)
{
    RWByteAddressBuffer histogram = ResourceDescriptorHeap[g_Average.HistogramIndex];
    float weight = groupIndex == 0 ? 0.0 : float(histogram.Load(groupIndex * 4));
    histogram.Store(groupIndex * 4, 0);

    s_Prefix[groupIndex] = weight;
    GroupMemoryBarrierWithGroupSync();

    for (uint offset = 1; offset < HistogramBinCount; offset <<= 1)
    {
        float addend = groupIndex >= offset ? s_Prefix[groupIndex - offset] : 0.0;
        GroupMemoryBarrierWithGroupSync();
        s_Prefix[groupIndex] += addend;
        GroupMemoryBarrierWithGroupSync();
    }

    float total = s_Prefix[HistogramBinCount - 1];
    float prefix = s_Prefix[groupIndex];
    float kept = max(0.0, min(prefix, g_Average.HighPercentile * total) - max(prefix - weight, g_Average.LowPercentile * total));

    s_WeightedBins[groupIndex] = kept * float(groupIndex);
    s_Weights[groupIndex] = kept;
    GroupMemoryBarrierWithGroupSync();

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
        float targetExposure = (0.65 * 100.0) / (78.0 * exp2(ev100));

        RWByteAddressBuffer exposure = ResourceDescriptorHeap[g_Average.ExposureIndex];
        float previousExposure = asfloat(exposure.Load(0));
        if (previousExposure <= 0.0)
        {
            previousExposure = targetExposure;
        }

        exposure.Store(0, asuint(exp2(lerp(log2(previousExposure), log2(targetExposure), g_Average.TimeCoefficient))));
    }
}
