#include "Common/Bindless.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Common/Samplers.hlsli"
#include "Shared/BloomDownConstants.hlsli"

PASS_CONSTANTS(BloomDownConstants, g_BloomDown);

float Luma(float3 color)
{
    return dot(color, float3(0.2126, 0.7152, 0.0722));
}

float3 Prefilter(float3 color)
{
    float knee = max(g_BloomDown.Threshold * 0.5, 1e-4);
    float brightness = max(color.r, max(color.g, color.b));
    float soft = clamp(brightness - g_BloomDown.Threshold + knee, 0.0, 2.0 * knee);
    soft = soft * soft / (4.0 * knee);
    float contribution = max(soft, brightness - g_BloomDown.Threshold) / max(brightness, 1e-4);
    return min(color * max(contribution, 0.0), g_BloomDown.MaxLuminance);
}

float4 PSMain(FullscreenVaryings input) : SV_Target
{
    Texture2D<float4> source = ResourceDescriptorHeap[g_BloomDown.SourceIndex];
    SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
    float2 t = g_BloomDown.SourceTexelSize;
    float2 uv = input.Uv;

    float3 a = source.SampleLevel(linearClamp, uv + t * float2(-2.0, 2.0), 0).rgb;
    float3 b = source.SampleLevel(linearClamp, uv + t * float2(0.0, 2.0), 0).rgb;
    float3 c = source.SampleLevel(linearClamp, uv + t * float2(2.0, 2.0), 0).rgb;
    float3 d = source.SampleLevel(linearClamp, uv + t * float2(-2.0, 0.0), 0).rgb;
    float3 e = source.SampleLevel(linearClamp, uv, 0).rgb;
    float3 f = source.SampleLevel(linearClamp, uv + t * float2(2.0, 0.0), 0).rgb;
    float3 g = source.SampleLevel(linearClamp, uv + t * float2(-2.0, -2.0), 0).rgb;
    float3 h = source.SampleLevel(linearClamp, uv + t * float2(0.0, -2.0), 0).rgb;
    float3 i = source.SampleLevel(linearClamp, uv + t * float2(2.0, -2.0), 0).rgb;
    float3 j = source.SampleLevel(linearClamp, uv + t * float2(-1.0, 1.0), 0).rgb;
    float3 k = source.SampleLevel(linearClamp, uv + t * float2(1.0, 1.0), 0).rgb;
    float3 l = source.SampleLevel(linearClamp, uv + t * float2(-1.0, -1.0), 0).rgb;
    float3 m = source.SampleLevel(linearClamp, uv + t * float2(1.0, -1.0), 0).rgb;

    float3 result;
    if (g_BloomDown.FirstPass != 0)
    {
        float3 g0 = (a + b + d + e) * 0.25;
        float3 g1 = (b + c + e + f) * 0.25;
        float3 g2 = (d + e + g + h) * 0.25;
        float3 g3 = (e + f + h + i) * 0.25;
        float3 g4 = (j + k + l + m) * 0.25;
        float w0 = 1.0 / (1.0 + Luma(g0));
        float w1 = 1.0 / (1.0 + Luma(g1));
        float w2 = 1.0 / (1.0 + Luma(g2));
        float w3 = 1.0 / (1.0 + Luma(g3));
        float w4 = 1.0 / (1.0 + Luma(g4));
        result = (g0 * w0 + g1 * w1 + g2 * w2 + g3 * w3 + g4 * w4) / (w0 + w1 + w2 + w3 + w4);
        result = Prefilter(result);
    }
    else
    {
        result = e * 0.125;
        result += (a + c + g + i) * 0.03125;
        result += (b + d + f + h) * 0.0625;
        result += (j + k + l + m) * 0.125;
    }

    return float4(max(result, 0.0), 1.0);
}
