#pragma once

#include "Common/Samplers.hlsli"

static const float LocalExposureMinGain = 0.5;
static const float LocalExposureMaxGain = 2.0;
static const float LocalExposureEdgeStop = 1.0;

float SampleBaseLayer(uint regionIndex, float2 uv)
{
    Texture2D<float> region = ResourceDescriptorHeap[regionIndex];
    SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
    uint width;
    uint height;
    region.GetDimensions(width, height);
    float2 size = float2(width, height);

    float2 coord = uv * size - 0.5;
    float2 f = frac(coord);
    float2 base = coord - f;

    float2 f2 = f * f;
    float2 f3 = f2 * f;
    float2 w0 = (1.0 - f) * (1.0 - f) * (1.0 - f) / 6.0;
    float2 w1 = (3.0 * f3 - 6.0 * f2 + 4.0) / 6.0;
    float2 w2 = (-3.0 * f3 + 3.0 * f2 + 3.0 * f + 1.0) / 6.0;
    float2 w3 = f3 / 6.0;

    float2 s0 = w0 + w1;
    float2 s1 = w2 + w3;
    float2 t0 = (base + w1 / s0 - 0.5) / size;
    float2 t1 = (base + 2.0 + w3 / s1 - 0.5) / size;

    float c00 = region.SampleLevel(linearClamp, float2(t0.x, t0.y), 0);
    float c10 = region.SampleLevel(linearClamp, float2(t1.x, t0.y), 0);
    float c01 = region.SampleLevel(linearClamp, float2(t0.x, t1.y), 0);
    float c11 = region.SampleLevel(linearClamp, float2(t1.x, t1.y), 0);

    return lerp(lerp(c00, c10, s1.x), lerp(c01, c11, s1.x), s1.y);
}

float CalculateLocalExposureGain(float regionLog, float frameLog, float pixelLog, float strength)
{
    float gain = clamp(exp2((frameLog - regionLog) * strength), LocalExposureMinGain, LocalExposureMaxGain);
    float edge = (pixelLog - regionLog) / LocalExposureEdgeStop;
    return lerp(1.0, gain, exp(-edge * edge));
}
