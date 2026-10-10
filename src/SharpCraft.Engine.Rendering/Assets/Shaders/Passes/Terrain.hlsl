#include "Common/Bindless.hlsli"
#include "Common/Samplers.hlsli"
#include "Common/Lighting.hlsli"
#include "Common/Shadows.hlsli"
#include "Common/Clusters.hlsli"
#include "Common/Ibl.hlsli"
#include "Shared/FrameConstants.hlsli"
#include "Shared/TerrainConstants.hlsli"

PASS_CONSTANTS(TerrainConstants, g_Terrain);
CONSTANT_BUFFER(FrameConstants, g_Frame);

static const uint TerrainVertexStride = 32;
static const uint UvByteOffset = 12;
static const uint NormalByteOffset = 20;

static const uint MaterialNormalMap = 1;
static const uint MaterialAmbientOcclusionMap = 2;
static const uint MaterialMetallicMap = 4;
static const uint MaterialRoughnessMap = 8;
static const uint MaterialScreenOcclusion = 16;

static const float AlphaCutoff = 0.1;
static const float DefaultRoughness = 0.7;
static const float ShadowNormalOffsetPerSplit = 0.0016;
static const uint LightingFlagIbl = 1;
static const uint ClusterIndexStride = 4;

struct TerrainVaryings
{
    float4 Position : SV_Position;
    float3 WorldPosition : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float2 TexCoord : TEXCOORD2;
    float3 Tangent : TEXCOORD3;
    float3 Bitangent : TEXCOORD4;
};

TerrainVaryings VSMain(uint vertexId : SV_VertexID)
{
    ByteAddressBuffer vertices = ResourceDescriptorHeap[g_Terrain.VertexBufferIndex];
    uint offset = vertexId * TerrainVertexStride;

    float3 position = asfloat(vertices.Load3(offset));
    float2 uv = asfloat(vertices.Load2(offset + UvByteOffset));
    float3 normal = normalize(asfloat(vertices.Load3(offset + NormalByteOffset)));

    float3 worldPosition = position + g_Terrain.ChunkOrigin;

    float3 tangent = abs(normal.y) > 0.5 ? float3(1.0, 0.0, 0.0)
        : abs(normal.z) > 0.5 ? float3(1.0, 0.0, 0.0)
        : float3(0.0, 0.0, 1.0);
    tangent = normalize(tangent - dot(tangent, normal) * normal);

    TerrainVaryings output;
    output.Position = mul(float4(worldPosition, 1.0), g_Frame.ViewProjection);
    output.WorldPosition = worldPosition;
    output.Normal = normal;
    output.TexCoord = uv;
    output.Tangent = tangent;
    output.Bitangent = cross(normal, tangent);
    return output;
}

float4 SampleMaterial(uint textureIndex, float2 uv)
{
    Texture2D<float4> material = ResourceDescriptorHeap[textureIndex];
    SamplerState pointClamp = SamplerDescriptorHeap[SamplerPointClamp];
    return material.Sample(pointClamp, uv);
}

float3 AmbientFallback(float3 albedo, float ao)
{
    float3 skyDir = normalize(-g_Frame.SunDirection);
    float skyFactor = smoothstep(-0.15, 0.4, skyDir.y);
    float3 twilight = lerp(float3(1.0, 0.5, 0.2), float3(0.4, 0.6, 1.0), smoothstep(0.0, 0.3, skyDir.y));
    return twilight * skyFactor * 0.15 * albedo * ao;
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

float SunShadow(float3 worldPosition, float3 n, float3 l)
{
    uint cascadeCount = min(g_Frame.CascadeCount, 4u);
    uint layer = SelectShadowCascade(worldPosition, g_Frame.View, g_Frame.CascadeSplits, cascadeCount);

    float3 shadowPosition = worldPosition + n * (g_Frame.CascadeSplits[layer] * ShadowNormalOffsetPerSplit);
    float4 lightSpacePosition = mul(float4(shadowPosition, 1.0), CascadeShadowMatrix(layer));
    Texture2DArray<float> shadowMap = ResourceDescriptorHeap[g_Frame.ShadowMapIndex];
    return CalcShadowCsm(
        shadowMap,
        lightSpacePosition,
        layer,
        n,
        l,
        g_Frame.PenumbraScales[layer],
        g_Frame.DepthRanges[layer],
        g_Frame.ShadowMapTexelSize);
}

float3 ClusteredPointLights(float4 position, float3 worldPosition, float3 v, float3 n, float3 f0, float3 albedo, float metallic, float roughness)
{
    float viewZ = mul(float4(worldPosition, 1.0), g_Frame.View).z;
    uint cluster = ClusterIndex(position.xy, viewZ, g_Frame.ScreenSize);
    ByteAddressBuffer counts = ResourceDescriptorHeap[g_Frame.ClusterCountsIndex];
    ByteAddressBuffer indices = ResourceDescriptorHeap[g_Frame.ClusterIndicesIndex];
    uint count = counts.Load(cluster * ClusterIndexStride);

    float3 lo = float3(0.0, 0.0, 0.0);
    for (uint i = 0; i < count; i++)
    {
        uint lightIndex = indices.Load((cluster * ClusterMaxLightsPerCluster + i) * ClusterIndexStride);
        PointLight light = LoadPointLight(g_Frame.ClusterLightsIndex, g_Frame.ClusterLightsByteOffset, lightIndex);
        float3 toLight;
        float3 radiance = PointLightRadiance(light, worldPosition, toLight);
        lo += CalcPbrLighting(toLight, v, n, f0, albedo, metallic, roughness, radiance);
    }

    return lo;
}

void PSDepthPrepass(TerrainVaryings input)
{
    if (SampleMaterial(g_Terrain.AlbedoIndex, input.TexCoord).a < AlphaCutoff)
    {
        discard;
    }
}

float4 PSMain(TerrainVaryings input) : SV_Target
{
    float4 texColor = SampleMaterial(g_Terrain.AlbedoIndex, input.TexCoord);
    if (texColor.a < AlphaCutoff)
    {
        discard;
    }

    float3 albedo = texColor.rgb;
    uint flags = g_Terrain.MaterialFlags;

    float3 n;
    if ((flags & MaterialNormalMap) != 0)
    {
        float3 baseNormal = SampleMaterial(g_Terrain.NormalIndex, input.TexCoord).rgb * 2.0 - 1.0;
        baseNormal.xy *= g_Terrain.NormalStrength;
        n = normalize(input.Tangent * baseNormal.x + input.Bitangent * baseNormal.y + input.Normal * baseNormal.z);
    }
    else
    {
        n = normalize(input.Normal);
    }

    float metallic = 0.0;
    if ((flags & MaterialMetallicMap) != 0)
    {
        metallic = SampleMaterial(g_Terrain.MetallicIndex, input.TexCoord).r * g_Terrain.MetallicStrength;
    }

    float roughness = DefaultRoughness;
    if ((flags & MaterialRoughnessMap) != 0)
    {
        roughness = SampleMaterial(g_Terrain.RoughnessIndex, input.TexCoord).r * g_Terrain.RoughnessStrength;
    }
    roughness = clamp(roughness, 0.05, 1.0);

    float ao = 1.0;
    if ((flags & MaterialAmbientOcclusionMap) != 0)
    {
        float occlusion = SampleMaterial(g_Terrain.AmbientOcclusionIndex, input.TexCoord).r;
        ao = saturate(lerp(1.0, occlusion, g_Terrain.AmbientOcclusionStrength));
    }

    float3 v = normalize(g_Frame.CameraPosition - input.WorldPosition);
    roughness = SpecularAntiAliasing(n, roughness);
    float3 f0 = lerp(float3(0.04, 0.04, 0.04), albedo, metallic);

    float3 sunRadiance = g_Frame.SunColor * g_Frame.SunIlluminance;
    float3 lo = float3(0.0, 0.0, 0.0);
    if (length(sunRadiance) > 0.0)
    {
        float3 l = normalize(-g_Frame.SunDirection);
        float shadow = 0.0;
        if (g_Frame.CascadeCount > 0)
        {
            shadow = SunShadow(input.WorldPosition, n, l);
        }

        lo += (1.0 - shadow) * CalcPbrLighting(l, v, n, f0, albedo, metallic, roughness, sunRadiance);
    }

    lo += ClusteredPointLights(input.Position, input.WorldPosition, v, n, f0, albedo, metallic, roughness);

    float3 ambient;
    if ((g_Frame.LightingFlags & LightingFlagIbl) != 0)
    {
        ambient = EvaluateIbl(
            n,
            input.Normal,
            v,
            albedo,
            metallic,
            roughness,
            ao,
            g_Frame.IrradianceIndex,
            g_Frame.PrefilterIndex,
            g_Frame.DfgIndex,
            g_Frame.PrefilterMaxMip);
    }
    else
    {
        ambient = AmbientFallback(albedo, ao);
    }

    if ((flags & MaterialScreenOcclusion) != 0)
    {
        Texture2D<float> screenOcclusion = ResourceDescriptorHeap[g_Terrain.ScreenOcclusionIndex];
        ambient *= screenOcclusion.Load(int3(input.Position.xy, 0));
    }

    return float4(ambient + lo, 1.0);
}
