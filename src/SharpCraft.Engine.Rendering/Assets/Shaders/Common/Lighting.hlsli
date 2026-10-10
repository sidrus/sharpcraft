#pragma once

#include "Common/Math.hlsli"
#include "Common/Brdf.hlsli"

static const float SPECULAR_AA_VARIANCE_SCALE = 0.25;
static const float SPECULAR_AA_MAX_KERNEL_ROUGHNESS = 0.18;

float3 CalcPbrLighting(float3 l, float3 v, float3 n, float3 f0, float3 albedo, float metallic, float roughness, float3 lightColor)
{
    float3 h = normalize(v + l);
    float nDotV = max(dot(n, v), 1e-4);
    float nDotL = max(dot(n, l), 1e-4);
    float vDotH = max(dot(v, h), 0.0);

    float alpha = roughness * roughness;

    float d = DistributionGgx(n, h, roughness);
    float visibility = VisibilitySmithGgxCorrelated(nDotV, nDotL, alpha);
    float3 f = FresnelSchlick(vDotH, f0);
    float3 specular = d * visibility * f;

    float3 kD = (1.0 - f) * (1.0 - metallic);
    float3 diffuse = kD * albedo / PI;

    return (diffuse + specular) * lightColor * nDotL;
}

float SpecularAntiAliasing(float3 normal, float roughness)
{
    float3 dndu = ddx(normal);
    float3 dndv = ddy(normal);
    float variance = SPECULAR_AA_VARIANCE_SCALE * (dot(dndu, dndu) + dot(dndv, dndv));
    float kernelRoughness = min(2.0 * variance, SPECULAR_AA_MAX_KERNEL_ROUGHNESS);
    return saturate(roughness + kernelRoughness);
}
