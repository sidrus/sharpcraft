#include "Common/Bindless.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Common/Math.hlsli"
#include "Common/Samplers.hlsli"
#include "Common/Screen.hlsli"
#include "Shared/FrameConstants.hlsli"
#include "Shared/GtaoConstants.hlsli"

PASS_CONSTANTS(GtaoConstants, g_Gtao);
CONSTANT_BUFFER(FrameConstants, g_Frame);

static const uint GtaoDirections = 8;
static const uint GtaoSteps = 4;
static const float GtaoMaxRadiusUv = 0.08;

float GtaoHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float ReadDepth(Texture2D<float> depth, float2 uv)
{
    SamplerState pointClamp = SamplerDescriptorHeap[SamplerPointClamp];
    return depth.SampleLevel(pointClamp, uv, 0);
}

float3 ViewPositionFromDepth(float2 uv, float depth)
{
    float4 world = mul(float4(ScreenUvToNdc(uv), depth, 1.0), g_Frame.InverseViewProjection);
    return mul(float4(world.xyz / world.w, 1.0), g_Frame.View).xyz;
}

float PSMain(FullscreenVaryings input) : SV_Target
{
    Texture2D<float> depthTexture = ResourceDescriptorHeap[g_Gtao.DepthIndex];
    float2 uv = input.Uv;
    float depth = ReadDepth(depthTexture, uv);
    if (depth <= 0.0)
    {
        return 1.0;
    }

    float3 p = ViewPositionFromDepth(uv, depth);
    Texture2D<float4> normalRoughness = ResourceDescriptorHeap[g_Gtao.NormalRoughnessIndex];
    float3 worldNormal = normalRoughness.Load(int3(input.Position.xy, 0)).xyz;
    float3 normal = normalize(mul(float4(worldNormal, 0.0), g_Frame.View).xyz);

    float2 radiusUv = min(g_Gtao.Radius * 0.5 * g_Gtao.ProjectionScale / max(-p.z, 1e-3), GtaoMaxRadiusUv);
    float rotation = (GtaoHash(input.Position.xy) + g_Gtao.FrameJitter) * TWO_PI;
    float occlusion = 0.0;

    for (uint d = 0; d < GtaoDirections; d++)
    {
        float angle = rotation + float(d) / float(GtaoDirections) * TWO_PI;
        float2 direction = float2(cos(angle), sin(angle));
        for (uint s = 0; s < GtaoSteps; s++)
        {
            float t = (float(s) + 1.0) / float(GtaoSteps);
            float2 sampleUv = uv + direction * radiusUv * t;
            if (any(sampleUv < 0.0) || any(sampleUv > 1.0))
            {
                continue;
            }

            float sampleDepth = ReadDepth(depthTexture, sampleUv);
            if (sampleDepth <= 0.0)
            {
                continue;
            }

            float3 difference = ViewPositionFromDepth(sampleUv, sampleDepth) - p;
            float distance = length(difference);
            if (distance < 1e-4)
            {
                continue;
            }

            float falloff = saturate(1.0 - distance / g_Gtao.Radius);
            float facing = max(dot(normal, difference / distance), 0.0);
            occlusion += facing * falloff;
        }
    }

    occlusion = occlusion / float(GtaoDirections * GtaoSteps) * g_Gtao.Intensity;
    return saturate(1.0 - occlusion);
}
