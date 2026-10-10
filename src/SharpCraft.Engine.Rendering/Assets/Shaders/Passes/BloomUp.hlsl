#include "Common/Bindless.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Common/Samplers.hlsli"
#include "Shared/BloomUpConstants.hlsli"

PASS_CONSTANTS(BloomUpConstants, g_BloomUp);

float4 PSMain(FullscreenVaryings input) : SV_Target
{
    Texture2D<float4> source = ResourceDescriptorHeap[g_BloomUp.SourceIndex];
    Texture2D<float4> base = ResourceDescriptorHeap[g_BloomUp.BaseIndex];
    SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
    float2 t = g_BloomUp.SourceTexelSize;
    float2 uv = input.Uv;

    float3 a = source.SampleLevel(linearClamp, uv + t * float2(-1.0, 1.0), 0).rgb;
    float3 b = source.SampleLevel(linearClamp, uv + t * float2(0.0, 1.0), 0).rgb;
    float3 c = source.SampleLevel(linearClamp, uv + t * float2(1.0, 1.0), 0).rgb;
    float3 d = source.SampleLevel(linearClamp, uv + t * float2(-1.0, 0.0), 0).rgb;
    float3 e = source.SampleLevel(linearClamp, uv, 0).rgb;
    float3 f = source.SampleLevel(linearClamp, uv + t * float2(1.0, 0.0), 0).rgb;
    float3 g = source.SampleLevel(linearClamp, uv + t * float2(-1.0, -1.0), 0).rgb;
    float3 h = source.SampleLevel(linearClamp, uv + t * float2(0.0, -1.0), 0).rgb;
    float3 i = source.SampleLevel(linearClamp, uv + t * float2(1.0, -1.0), 0).rgb;

    float3 tent = (e * 4.0 + (b + d + f + h) * 2.0 + (a + c + g + i)) * (1.0 / 16.0);
    float3 downsampled = base.SampleLevel(linearClamp, uv, 0).rgb;
    return float4(lerp(downsampled, tent, g_BloomUp.Weight), 1.0);
}
