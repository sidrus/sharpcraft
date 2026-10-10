#include "Common/Bindless.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Common/Samplers.hlsli"
#include "Common/Screen.hlsli"
#include "Shared/TaaConstants.hlsli"

CONSTANT_BUFFER(TaaConstants, g_Taa);

static const float MinReprojectionDepth = 1e-4;

float3 RgbToYCoCg(float3 color)
{
    return float3(
        0.25 * color.r + 0.5 * color.g + 0.25 * color.b,
        0.5 * color.r - 0.5 * color.b,
        -0.25 * color.r + 0.5 * color.g - 0.25 * color.b);
}

float3 YCoCgToRgb(float3 color)
{
    float t = color.x - color.z;
    return float3(t + color.y, color.x + color.z, t - color.y);
}

float4 PSMain(FullscreenVaryings input) : SV_Target
{
    Texture2D<float4> currentColor = ResourceDescriptorHeap[g_Taa.CurrentIndex];
    SamplerState pointClamp = SamplerDescriptorHeap[SamplerPointClamp];
    float3 current = currentColor.SampleLevel(pointClamp, input.Uv, 0).rgb;

    if (g_Taa.HistoryValid == 0)
    {
        return float4(current, 1.0);
    }

    Texture2D<float> depthTexture = ResourceDescriptorHeap[g_Taa.DepthIndex];
    float depth = max(depthTexture.SampleLevel(pointClamp, input.Uv, 0), MinReprojectionDepth);
    float4 worldH = mul(float4(input.Ndc, depth, 1.0), g_Taa.InverseViewProjection);
    float3 worldPosition = worldH.xyz / worldH.w;

    float4 previousClip = mul(float4(worldPosition, 1.0), g_Taa.PreviousViewProjection);
    float2 previousUv = NdcToScreenUv(previousClip.xy / previousClip.w);

    if (any(previousUv < 0.0) || any(previousUv > 1.0))
    {
        return float4(current, 1.0);
    }

    Texture2D<float4> historyColor = ResourceDescriptorHeap[g_Taa.HistoryIndex];
    SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
    float3 history = historyColor.SampleLevel(linearClamp, previousUv, 0).rgb * g_Taa.HistoryScale;

    float3 neighborhoodMin = float3(1e9, 1e9, 1e9);
    float3 neighborhoodMax = float3(-1e9, -1e9, -1e9);
    for (int y = -1; y <= 1; y++)
    {
        for (int x = -1; x <= 1; x++)
        {
            float2 uv = input.Uv + float2(x, y) * g_Taa.TexelSize;
            float3 neighbor = RgbToYCoCg(currentColor.SampleLevel(pointClamp, uv, 0).rgb);
            neighborhoodMin = min(neighborhoodMin, neighbor);
            neighborhoodMax = max(neighborhoodMax, neighbor);
        }
    }

    history = YCoCgToRgb(clamp(RgbToYCoCg(history), neighborhoodMin, neighborhoodMax));
    return float4(lerp(history, current, g_Taa.BlendFactor), 1.0);
}
