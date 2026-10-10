#include "Common/Bindless.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Common/Math.hlsli"
#include "Common/Samplers.hlsli"
#include "Common/Screen.hlsli"
#include "Common/Shadows.hlsli"
#include "Shared/FrameConstants.hlsli"
#include "Shared/VolumetricMarchConstants.hlsli"

PASS_CONSTANTS(VolumetricMarchConstants, g_March);
CONSTANT_BUFFER(FrameConstants, g_Frame);

static const float FogBaseHeight = 63.0;
static const float FogHeightFalloff = 0.04;
static const float FogFloorFade = 8.0;
static const float AmbientScatter = 0.12;
static const float ShadowReferenceOffset = 0.0008;

float PhaseHenyeyGreenstein(float cosTheta, float g)
{
    float g2 = g * g;
    float denominator = 1.0 + g2 - 2.0 * g * cosTheta;
    return (1.0 / (4.0 * PI)) * (1.0 - g2) / (denominator * sqrt(max(denominator, 1e-4)));
}

float4x4 CascadeShadowMatrix(uint layer)
{
    switch (layer)
    {
        case 0:
            return g_Frame.ShadowMatrix0;
        case 1:
            return g_Frame.ShadowMatrix1;
        case 2:
            return g_Frame.ShadowMatrix2;
        default:
            return g_Frame.ShadowMatrix3;
    }
}

float SunVisibility(float3 worldPosition)
{
    uint cascadeCount = min(g_Frame.CascadeCount, 4u);
    if (cascadeCount == 0)
    {
        return 1.0;
    }

    uint layer = SelectShadowCascade(worldPosition, g_Frame.View, g_Frame.CascadeSplits, cascadeCount);
    float4 lightSpacePosition = mul(float4(worldPosition, 1.0), CascadeShadowMatrix(layer));
    float3 projected = lightSpacePosition.xyz / lightSpacePosition.w;
    float2 uv = NdcToScreenUv(projected.xy);
    if (any(uv < 0.0) || any(uv > 1.0) || projected.z < 0.0)
    {
        return 1.0;
    }

    Texture2DArray<float> shadowMap = ResourceDescriptorHeap[g_Frame.ShadowMapIndex];
    SamplerComparisonState shadowCompare = SamplerDescriptorHeap[SamplerShadowCompare];
    return shadowMap.SampleCmpLevelZero(shadowCompare, float3(uv, float(layer)), projected.z + ShadowReferenceOffset);
}

float4 PSMain(FullscreenVaryings input) : SV_Target
{
    float2 ndc = input.Ndc;
    float3 cameraPosition = g_Frame.CameraPosition;

    float4 middle = mul(float4(ndc, 0.5, 1.0), g_Frame.InverseViewProjection);
    float3 rayDir = normalize(middle.xyz / middle.w - cameraPosition);

    Texture2D<float> sceneDepth = ResourceDescriptorHeap[g_March.DepthIndex];
    uint2 fullSize = uint2(g_Frame.ScreenSize);
    uint2 depthTexel = min(uint2(input.Uv * g_Frame.ScreenSize), fullSize - 1);
    float depth = sceneDepth.Load(int3(depthTexel, 0));

    float rayLength = g_March.MaxDistance;
    if (depth > 0.0)
    {
        float4 world = mul(float4(ndc, depth, 1.0), g_Frame.InverseViewProjection);
        rayLength = min(length(world.xyz / world.w - cameraPosition), g_March.MaxDistance);
    }

    uint steps = g_March.Steps;
    float dt = rayLength / float(steps);
    float dither = frac(dot(input.Position.xy, float2(0.7548776662, 0.5698402909)) + g_March.FrameJitter);

    float3 toSun = normalize(-g_Frame.SunDirection);
    float3 sunRadiance = g_Frame.SunColor * g_Frame.SunIlluminance;
    float phase = PhaseHenyeyGreenstein(dot(rayDir, toSun), g_March.MieG);
    float3 ambient = g_March.FogColor * AmbientScatter;

    float3 inscatter = 0.0;
    float transmittance = 1.0;
    for (uint i = 0; i < steps; i++)
    {
        float t = (float(i) + dither) * dt;
        float3 p = cameraPosition + rayDir * t;

        float heightFog = exp(-max(p.y - FogBaseHeight, 0.0) * FogHeightFalloff)
            * smoothstep(FogBaseHeight - FogFloorFade, FogBaseHeight, p.y);
        float density = g_March.Density * heightFog;
        if (density <= 0.0)
        {
            continue;
        }

        float sigmaT = density * (1.0 + g_March.Extinction / max(g_March.Density, 1e-5));
        float visibility = SunVisibility(p);
        float3 stepScatter = (sunRadiance * phase * visibility + ambient) * density * dt;
        inscatter += transmittance * stepScatter;
        transmittance *= exp(-sigmaT * dt);
    }

    float fade = saturate(g_March.Intensity);
    return float4(inscatter * g_March.Intensity, 1.0 - fade * (1.0 - transmittance));
}
