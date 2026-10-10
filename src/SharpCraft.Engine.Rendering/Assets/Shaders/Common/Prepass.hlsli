#pragma once

#include "Common/Screen.hlsli"

struct PrepassOutput
{
    float4 NormalRoughness : SV_Target0;
    float2 Velocity : SV_Target1;
};

float2 CalculateVelocity(float3 worldPosition, float4x4 viewProjection, float4x4 previousViewProjection)
{
    float4 current = mul(float4(worldPosition, 1.0), viewProjection);
    float4 previous = mul(float4(worldPosition, 1.0), previousViewProjection);
    return NdcToScreenUv(current.xy / current.w) - NdcToScreenUv(previous.xy / previous.w);
}

PrepassOutput CreatePrepassOutput(float3 normal, float perceptualRoughness, float2 velocity)
{
    PrepassOutput output;
    output.NormalRoughness = float4(normal, perceptualRoughness);
    output.Velocity = velocity;
    return output;
}
