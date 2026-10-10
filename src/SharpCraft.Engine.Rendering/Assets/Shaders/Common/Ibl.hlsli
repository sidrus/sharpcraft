#pragma once

#include "Common/Atmosphere.hlsli"
#include "Common/Math.hlsli"
#include "Common/Samplers.hlsli"

static const int IblSkyCaptureSamples = 16;

float3 CubeDirection(uint face, float2 uv)
{
    float2 st = uv * 2.0 - 1.0;
    switch (face)
    {
        case 0:
            return normalize(float3(1.0, -st.y, -st.x));
        case 1:
            return normalize(float3(-1.0, -st.y, st.x));
        case 2:
            return normalize(float3(st.x, 1.0, st.y));
        case 3:
            return normalize(float3(st.x, -1.0, -st.y));
        case 4:
            return normalize(float3(st.x, -st.y, 1.0));
        default:
            return normalize(float3(-st.x, -st.y, -1.0));
    }
}

float RadicalInverseVdc(uint bits)
{
    return float(reversebits(bits)) * 2.3283064365386963e-10;
}

float2 Hammersley(uint i, uint n)
{
    return float2(float(i) / float(n), RadicalInverseVdc(i));
}

float3 ImportanceSampleGgx(float2 xi, float3 n, float roughness)
{
    float a = roughness * roughness;
    float phi = 2.0 * PI * xi.x;
    float cosTheta = sqrt((1.0 - xi.y) / (1.0 + (a * a - 1.0) * xi.y));
    float sinTheta = sqrt(1.0 - cosTheta * cosTheta);

    float3 h = float3(cos(phi) * sinTheta, sin(phi) * sinTheta, cosTheta);

    float3 up = abs(n.z) < 0.999 ? float3(0.0, 0.0, 1.0) : float3(1.0, 0.0, 0.0);
    float3 tangent = normalize(cross(up, n));
    float3 bitangent = cross(n, tangent);
    return normalize(tangent * h.x + bitangent * h.y + n * h.z);
}

float GeometrySchlickGgxIbl(float nDotV, float roughness)
{
    float k = (roughness * roughness) / 2.0;
    return nDotV / (nDotV * (1.0 - k) + k);
}

float GeometrySmithIbl(float nDotV, float nDotL, float roughness)
{
    return GeometrySchlickGgxIbl(nDotV, roughness) * GeometrySchlickGgxIbl(nDotL, roughness);
}

float3 FresnelSchlickRoughness(float cosTheta, float3 f0, float roughness)
{
    return f0 + (max(1.0 - roughness, f0) - f0) * pow(saturate(1.0 - cosTheta), 5.0);
}

float SpecularOcclusion(float nDotV, float ao, float roughness)
{
    return saturate(pow(nDotV + ao, exp2(-16.0 * roughness - 1.0)) - 1.0 + ao);
}

float3 CaptureSkyRadiance(float3 direction, float3 toSun, float3 sunColor, float mieG, float sunIlluminance, float nightSkyLuminance)
{
    float3 v = normalize(direction);
    float3 sky = SkyRadiance(v, normalize(toSun), sunColor * sunIlluminance, mieG, IblSkyCaptureSamples);
    return sky + NightSkyRadiance(v, nightSkyLuminance);
}

float3 EvaluateIbl(
    float3 n,
    float3 geometricNormal,
    float3 v,
    float3 albedo,
    float metallic,
    float roughness,
    float ao,
    uint irradianceIndex,
    uint prefilterIndex,
    uint dfgIndex,
    float prefilterMaxMip)
{
    TextureCube<float4> irradianceMap = ResourceDescriptorHeap[irradianceIndex];
    TextureCube<float4> prefilterMap = ResourceDescriptorHeap[prefilterIndex];
    Texture2D<float4> dfgLut = ResourceDescriptorHeap[dfgIndex];
    SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
    SamplerState trilinearClamp = SamplerDescriptorHeap[SamplerTrilinearClamp];

    float3 f0 = lerp(float3(0.04, 0.04, 0.04), albedo, metallic);
    float nDotV = max(dot(n, v), 1e-4);
    float3 f = FresnelSchlickRoughness(nDotV, f0, roughness);

    float2 dfg = dfgLut.SampleLevel(linearClamp, float2(nDotV, roughness), 0.0).rg;

    float3 r = reflect(-v, n);
    float3 prefiltered = prefilterMap.SampleLevel(trilinearClamp, r, roughness * prefilterMaxMip).rgb;
    float3 singleScatter = f * dfg.x + dfg.y;

    float ess = dfg.x + dfg.y;
    float3 fAvg = f0 + (1.0 - f0) / 21.0;
    float3 multiScatter = singleScatter * fAvg * (1.0 - ess) / max(1.0 - fAvg * (1.0 - ess), 1e-4);
    float3 specular = prefiltered * (singleScatter + multiScatter);

    float3 kD = (1.0 - (singleScatter + multiScatter)) * (1.0 - metallic);
    float3 diffuse = irradianceMap.SampleLevel(linearClamp, n, 0.0).rgb * albedo * kD;

    float specularOcclusion = SpecularOcclusion(nDotV, ao, roughness);
    float horizon = saturate(1.0 + dot(r, normalize(geometricNormal)));
    specular *= specularOcclusion * horizon * horizon;

    return (diffuse + specular) * ao;
}
