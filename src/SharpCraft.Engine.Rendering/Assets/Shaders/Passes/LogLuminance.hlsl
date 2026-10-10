#include "Common/Bindless.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Common/Samplers.hlsli"
#include "Shared/LogLuminanceConstants.hlsli"

PASS_CONSTANTS(LogLuminanceConstants, g_LogLuminance);

static const float MinimumLuminance = 1e-4;

float LogLuminanceAt(Texture2D<float4> scene, SamplerState linearClamp, float2 uv)
{
    float luminance = dot(scene.SampleLevel(linearClamp, uv, 0).rgb, float3(0.2126, 0.7152, 0.0722));
    return log2(max(luminance, MinimumLuminance));
}

float PSMain(FullscreenVaryings input) : SV_Target
{
    Texture2D<float4> scene = ResourceDescriptorHeap[g_LogLuminance.SourceIndex];
    SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
    float2 offset = g_LogLuminance.SourceTexelSize * 0.5;
    return 0.25 * (LogLuminanceAt(scene, linearClamp, input.Uv + float2(-offset.x, -offset.y))
                 + LogLuminanceAt(scene, linearClamp, input.Uv + float2(offset.x, -offset.y))
                 + LogLuminanceAt(scene, linearClamp, input.Uv + float2(-offset.x, offset.y))
                 + LogLuminanceAt(scene, linearClamp, input.Uv + float2(offset.x, offset.y)));
}

float PSDownsample(FullscreenVaryings input) : SV_Target
{
    Texture2D<float> source = ResourceDescriptorHeap[g_LogLuminance.SourceIndex];
    SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
    float2 offset = g_LogLuminance.SourceTexelSize * 0.5;
    return 0.25 * (source.SampleLevel(linearClamp, input.Uv + float2(-offset.x, -offset.y), 0)
                 + source.SampleLevel(linearClamp, input.Uv + float2(offset.x, -offset.y), 0)
                 + source.SampleLevel(linearClamp, input.Uv + float2(-offset.x, offset.y), 0)
                 + source.SampleLevel(linearClamp, input.Uv + float2(offset.x, offset.y), 0));
}
