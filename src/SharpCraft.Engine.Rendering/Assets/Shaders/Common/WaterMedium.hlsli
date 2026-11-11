#pragma once

#include "Common/Math.hlsli"
#include "Common/Samplers.hlsli"

static const float WaterIor = 1.333;
static const float3 WaterAbsorption = float3(0.340, 0.0565, 0.00922);
static const float WaterScattering = 0.05;
static const float3 WaterExtinction = WaterAbsorption + WaterScattering;
static const float WaterLongDistance = 1000.0;

float3 CalculateWaterTransmittance(float distance)
{
    return exp(-WaterExtinction * distance);
}

float3 CalculateWaterInScatter(float distance, float3 ambient)
{
    return WaterScattering / WaterExtinction * (1.0 - CalculateWaterTransmittance(distance)) * ambient;
}

float3 CalculateWaterAmbient(float3 sunRadiance, float sunHeight, bool useIbl, uint irradianceIndex, float iblExposureScale)
{
    float3 ambient = sunRadiance * sunHeight * INV_PI;
    if (useIbl)
    {
        TextureCube<float4> irradiance = ResourceDescriptorHeap[irradianceIndex];
        SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
        ambient += irradiance.SampleLevel(linearClamp, float3(0.0, 1.0, 0.0), 0.0).rgb * iblExposureScale;
    }

    return ambient;
}

float FresnelDielectric(float cosIncident, float eta)
{
    float cosI = saturate(cosIncident);
    float sinTransmittedSquared = (1.0 - cosI * cosI) / (eta * eta);
    if (sinTransmittedSquared >= 1.0)
    {
        return 1.0;
    }

    float cosT = sqrt(1.0 - sinTransmittedSquared);
    float perpendicular = (cosI - eta * cosT) / (cosI + eta * cosT);
    float parallel = (eta * cosI - cosT) / (eta * cosI + cosT);
    return 0.5 * (perpendicular * perpendicular + parallel * parallel);
}
