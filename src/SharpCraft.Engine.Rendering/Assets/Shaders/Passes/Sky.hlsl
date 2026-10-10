#include "Common/Bindless.hlsli"
#include "Common/Atmosphere.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Shared/FrameConstants.hlsli"
#include "Shared/SkyConstants.hlsli"

PASS_CONSTANTS(SkyConstants, g_Sky);
CONSTANT_BUFFER(FrameConstants, g_Frame);

float StarNoise(float3 viewDir, float3 seed, float scale)
{
    return frac(sin(dot(viewDir, seed)) * scale);
}

float3 ComputeStars(float3 viewDir, float nightFactor)
{
    if (nightFactor < 0.01)
    {
        return float3(0.0, 0.0, 0.0);
    }

    float3 stars = float3(0.0, 0.0, 0.0);

    float starNoise1 = StarNoise(viewDir, float3(12.9898, 78.233, 45.164), 43758.5453);
    if (starNoise1 > 0.9997)
    {
        float brightness = (starNoise1 - 0.9997) / 0.0003;
        float3 starColor = lerp(float3(0.8, 0.9, 1.0), float3(1.0, 0.95, 0.8), frac(starNoise1 * 127.3));
        stars += starColor * brightness * 2.0;
    }

    float starNoise2 = StarNoise(viewDir, float3(93.989, 67.345, 23.654), 23421.631);
    if (starNoise2 > 0.999)
    {
        float brightness = (starNoise2 - 0.999) / 0.001;
        stars += float3(0.7, 0.8, 0.9) * brightness * 0.8;
    }

    float starNoise3 = StarNoise(viewDir, float3(34.534, 12.876, 89.123), 65432.123);
    if (starNoise3 > 0.998)
    {
        float brightness = (starNoise3 - 0.998) / 0.002;
        stars += float3(0.5, 0.55, 0.6) * brightness * 0.3;
    }

    float twinkle = 0.9 + 0.1 * sin(starNoise1 * 1000.0);

    return stars * nightFactor * twinkle;
}

float3 ComputeMoon(float3 viewDir, float nightFactor)
{
    if (g_Sky.MoonLuminance <= 0.0 || nightFactor < 0.1)
    {
        return float3(0.0, 0.0, 0.0);
    }

    float3 moonDirection = -normalize(g_Sky.MoonDirection);
    float cosMoon = dot(viewDir, moonDirection);

    float disk = smoothstep(0.9995, 0.9999, cosMoon);
    float glow = pow(max(cosMoon, 0.0), 32.0) * 0.15;

    float3 moon = g_Sky.MoonColor * disk * g_Sky.MoonLuminance;
    moon += g_Sky.MoonColor * glow * g_Sky.MoonLuminance * nightFactor;
    return moon;
}

float4 PSMain(FullscreenVaryings input) : SV_Target
{
    float4 worldH = mul(float4(input.Ndc, 0.5, 1.0), g_Frame.InverseViewProjection);
    float3 v = normalize(worldH.xyz / worldH.w - g_Frame.CameraPosition);
    float3 sunDirection = -normalize(g_Frame.SunDirection);
    float sunElevation = sunDirection.y;

    float3 sky = SkyRadiance(v, sunDirection, g_Frame.SunColor * g_Sky.SunIlluminance, g_Sky.MieG, int(g_Sky.Samples));

    float nightFactor = 1.0 - smoothstep(-0.14, 0.0, sunElevation);
    sky += NightSkyRadiance(v, g_Sky.NightSkyLuminance);
    sky += ComputeStars(v, nightFactor) * g_Sky.NightSkyLuminance;
    sky += ComputeMoon(v, nightFactor);

    return float4(sky, 1.0);
}
