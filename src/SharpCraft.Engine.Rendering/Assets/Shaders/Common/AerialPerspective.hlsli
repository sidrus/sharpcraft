#pragma once

#include "Common/Samplers.hlsli"

static const uint AERIAL_PERSPECTIVE_SLICE_COUNT = 32;
static const float AERIAL_PERSPECTIVE_SLICE_SIZE = 32.0;
static const float AERIAL_PERSPECTIVE_SLICE_DEPTH = 128.0;
static const float4 AERIAL_PERSPECTIVE_NONE = float4(0.0, 0.0, 0.0, 1.0);

float4 SampleAerialPerspectiveSlice(Texture2D<float4> atlas, SamplerState linearClamp, float2 uv, uint slice)
{
    float2 local = clamp(uv * AERIAL_PERSPECTIVE_SLICE_SIZE, 0.5, AERIAL_PERSPECTIVE_SLICE_SIZE - 0.5);
    float2 atlasUv = float2(
        (float(slice) * AERIAL_PERSPECTIVE_SLICE_SIZE + local.x) / (AERIAL_PERSPECTIVE_SLICE_SIZE * float(AERIAL_PERSPECTIVE_SLICE_COUNT)),
        local.y / AERIAL_PERSPECTIVE_SLICE_SIZE);
    return atlas.SampleLevel(linearClamp, atlasUv, 0);
}

float4 SampleAerialPerspective(uint atlasIndex, float2 uv, float distance)
{
    Texture2D<float4> atlas = ResourceDescriptorHeap[atlasIndex];
    SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];

    float w = distance / AERIAL_PERSPECTIVE_SLICE_DEPTH - 1.0;
    if (w < 0.0)
    {
        return lerp(AERIAL_PERSPECTIVE_NONE, SampleAerialPerspectiveSlice(atlas, linearClamp, uv, 0), saturate(w + 1.0));
    }

    uint lastSlice = AERIAL_PERSPECTIVE_SLICE_COUNT - 1;
    uint nearSlice = min(uint(w), lastSlice);
    uint farSlice = min(nearSlice + 1, lastSlice);
    float blend = saturate(w - float(nearSlice));
    return lerp(
        SampleAerialPerspectiveSlice(atlas, linearClamp, uv, nearSlice),
        SampleAerialPerspectiveSlice(atlas, linearClamp, uv, farSlice),
        blend);
}

float3 ApplyAerialPerspective(float3 color, float4 aerialPerspective)
{
    return color * aerialPerspective.a + aerialPerspective.rgb;
}
