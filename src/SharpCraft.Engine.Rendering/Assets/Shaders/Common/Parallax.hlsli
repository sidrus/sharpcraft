#pragma once

static const float ParallaxGrazingFadeStart = 0.5f;
static const float ParallaxGrazingFadeEnd = 0.2f;

void CalculateCotangentFrame(float3 normal, float3 worldPosition, float2 uv, out float3 tangent, out float3 bitangent)
{
    float3 positionDx = ddx(worldPosition);
    float3 positionDy = ddy(worldPosition);
    float2 uvDx = ddx(uv);
    float2 uvDy = ddy(uv);
    float3 dyPerpendicular = cross(positionDy, normal);
    float3 dxPerpendicular = cross(normal, positionDx);
    float orientation = dot(positionDx, dyPerpendicular) < 0.0f ? -1.0f : 1.0f;
    tangent = normalize(dyPerpendicular * uvDx.x + dxPerpendicular * uvDy.x) * orientation;
    bitangent = -normalize(dyPerpendicular * uvDx.y + dxPerpendicular * uvDy.y) * orientation;
}

float SampleParallaxDepth(Texture2DArray<float4> normalMap, SamplerState samplerState, float3 uvLayer, float2 uvDx, float2 uvDy)
{
    return 1.0f - normalMap.SampleGrad(samplerState, uvLayer, uvDx, uvDy).a;
}

float2 TraceParallaxOcclusion(Texture2DArray<float4> normalMap, SamplerState samplerState, float layer, float2 uv, float3 viewTangent, float depth, uint minSteps, uint maxSteps)
{
    float2 uvDx = ddx(uv);
    float2 uvDy = ddy(uv);
    float grazingFade = saturate((abs(viewTangent.z) - ParallaxGrazingFadeEnd) / (ParallaxGrazingFadeStart - ParallaxGrazingFadeEnd));
    if (grazingFade <= 0.0f)
    {
        return uv;
    }

    uint stepCount = (uint)lerp((float)maxSteps, (float)minSteps, saturate(abs(viewTangent.z)));
    float2 fullShift = float2(-viewTangent.x, viewTangent.y) / viewTangent.z * depth * grazingFade;
    float2 previousUv = uv;
    float previousGap = -SampleParallaxDepth(normalMap, samplerState, float3(uv, layer), uvDx, uvDy);
    if (previousGap >= 0.0f)
    {
        return uv;
    }

    [loop]
    for (uint step = 1; step <= stepCount; step++)
    {
        float layerDepth = (float)step / (float)stepCount;
        float2 currentUv = uv + fullShift * layerDepth;
        float gap = layerDepth - SampleParallaxDepth(normalMap, samplerState, float3(currentUv, layer), uvDx, uvDy);
        if (gap >= 0.0f)
        {
            return lerp(previousUv, currentUv, previousGap / (previousGap - gap));
        }

        previousUv = currentUv;
        previousGap = gap;
    }

    return uv + fullShift;
}
