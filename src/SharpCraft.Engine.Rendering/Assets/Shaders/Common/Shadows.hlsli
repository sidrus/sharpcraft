#pragma once

#include "Common/Math.hlsli"
#include "Common/Samplers.hlsli"
#include "Common/Screen.hlsli"

static const uint ShadowBlockerSearchSamples = 16;
static const uint ShadowFilterSamples = 32;
static const float ShadowSearchTexels = 8.0;
static const float ShadowGoldenAngle = 2.39996323;

float2 FibonacciDisk(uint index, uint count)
{
    float theta = float(index) * ShadowGoldenAngle;
    float r = sqrt(float(index + 1) / float(count));
    return float2(cos(theta), sin(theta)) * r;
}

float ShadowNoise(float3 seed, uint index)
{
    float4 seed4 = float4(seed, float(index));
    float dotProduct = dot(seed4, float4(12.9898, 78.233, 45.164, 94.673));
    return frac(sin(dotProduct) * 43758.5453);
}

float PenumbraRadiusTexels(float depthDelta, float depthRange, float penumbraScale, float texelSize)
{
    return 0.5 * penumbraScale * depthDelta * depthRange / texelSize;
}

float BlockerDepth(Texture2DArray<float> map, float2 uv, uint layer, float receiverDepth, float searchTexels, float texelSize)
{
    SamplerState pointClamp = SamplerDescriptorHeap[SamplerPointClamp];
    float sum = 0.0;
    uint found = 0;

    for (uint i = 0; i < ShadowBlockerSearchSamples; i++)
    {
        float2 offset = FibonacciDisk(i, ShadowBlockerSearchSamples) * texelSize * searchTexels;
        float depth = map.SampleLevel(pointClamp, float3(uv + offset, float(layer)), 0.0);
        if (depth > receiverDepth)
        {
            sum += depth;
            found++;
        }
    }

    return found == 0 ? -1.0 : sum / float(found);
}

uint SelectShadowCascade(float3 worldPosition, float4x4 view, float4 splits, uint cascadeCount)
{
    float viewDepth = -mul(float4(worldPosition, 1.0), view).z;
    uint layer = cascadeCount - 1;
    for (uint i = 0; i < cascadeCount; i++)
    {
        if (viewDepth < splits[i])
        {
            layer = i;
            break;
        }
    }

    return layer;
}

float CalcShadowCsm(Texture2DArray<float> map, float4 lightSpacePosition, uint layer, float3 normal, float3 lightDir, float penumbraScale, float depthRange, float texelSize)
{
    float3 projected = lightSpacePosition.xyz / lightSpacePosition.w;
    float2 uv = NdcToScreenUv(projected.xy);
    float receiverDepth = projected.z;

    if (any(uv < 0.0) || any(uv > 1.0) || receiverDepth < 0.0)
    {
        return 0.0;
    }

    float cosTheta = saturate(dot(normal, lightDir));
    float bias = max(0.0006 * (1.0 - cosTheta), 0.0001);
    float reference = receiverDepth + bias;

    float blockerDepth = BlockerDepth(map, uv, layer, reference, ShadowSearchTexels, texelSize);
    if (blockerDepth < 0.0)
    {
        return 0.0;
    }

    float penumbraWidth = clamp(
        PenumbraRadiusTexels(blockerDepth - receiverDepth, depthRange, penumbraScale, texelSize),
        1.0,
        ShadowSearchTexels);

    float rotation = ShadowNoise(floor(float3(uv, receiverDepth) * 1000.0), layer) * TWO_PI;
    float sinA = sin(rotation);
    float cosA = cos(rotation);

    SamplerComparisonState shadowCompare = SamplerDescriptorHeap[SamplerShadowCompare];
    float lit = 0.0;
    for (uint i = 0; i < ShadowFilterSamples; i++)
    {
        float2 d = FibonacciDisk(i, ShadowFilterSamples);
        float2 offset = float2(d.x * cosA - d.y * sinA, d.x * sinA + d.y * cosA);
        float2 sampleUv = uv + offset * texelSize * penumbraWidth;
        lit += map.SampleCmpLevelZero(shadowCompare, float3(sampleUv, float(layer)), reference);
    }

    return 1.0 - lit / float(ShadowFilterSamples);
}
