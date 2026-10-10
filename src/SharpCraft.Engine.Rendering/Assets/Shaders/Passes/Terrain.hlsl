#include "Common/Bindless.hlsli"
#include "Common/Samplers.hlsli"
#include "Common/Lighting.hlsli"
#include "Common/Shadows.hlsli"
#include "Common/Clusters.hlsli"
#include "Common/Ibl.hlsli"
#include "Common/LabPbr.hlsli"
#include "Common/Parallax.hlsli"
#include "Common/SkyVisibility.hlsli"
#include "Shared/FrameConstants.hlsli"
#include "Shared/TerrainConstants.hlsli"

PASS_CONSTANTS(TerrainConstants, g_Terrain);
CONSTANT_BUFFER(FrameConstants, g_Frame);

static const uint TerrainVertexStride = 32;
static const uint UvByteOffset = 12;
static const uint NormalByteOffset = 20;

static const uint MaterialNormalMap = 1;
static const uint MaterialAmbientOcclusionMap = 2;
static const uint MaterialSpecularMap = 4;
static const uint MaterialParallax = 8;
static const uint MaterialScreenOcclusion = 16;

static const float AlphaCutoff = 0.1;
static const float DefaultRoughness = 0.7;
static const float DefaultF0 = 0.04;
static const float MinRoughness = 0.05;
static const float BlockEmissionLuminance = 1000.0;
static const uint ParallaxMinSteps = 8;
static const uint ParallaxMaxSteps = 32;
static const float ShadowNormalOffsetPerSplit = 0.0016;
static const uint LightingFlagIbl = 1;
static const uint ClusterIndexStride = 4;

struct TerrainVaryings
{
    float4 Position : SV_Position;
    float3 WorldPosition : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float2 TexCoord : TEXCOORD2;
};

struct TerrainUv
{
    float Layer;
    float2 Uv;
};

TerrainVaryings VSMain(uint vertexId : SV_VertexID)
{
    ByteAddressBuffer vertices = ResourceDescriptorHeap[g_Terrain.VertexBufferIndex];
    uint offset = vertexId * TerrainVertexStride;

    float3 position = asfloat(vertices.Load3(offset));
    float2 uv = asfloat(vertices.Load2(offset + UvByteOffset));
    float3 normal = normalize(asfloat(vertices.Load3(offset + NormalByteOffset)));

    float3 worldPosition = position + g_Terrain.ChunkOrigin;

    TerrainVaryings output;
    output.Position = mul(float4(worldPosition, 1.0), g_Frame.ViewProjection);
    output.WorldPosition = worldPosition;
    output.Normal = normal;
    output.TexCoord = uv;
    return output;
}

TerrainUv DecodeTerrainUv(float2 encoded)
{
    TerrainUv decoded;
    decoded.Layer = floor(encoded.x * 0.5 + 0.25);
    decoded.Uv = float2(encoded.x - 2.0 * decoded.Layer, encoded.y);
    return decoded;
}

float4 SampleBlockArray(uint arrayIndex, float layer, float2 uv)
{
    Texture2DArray<float4> blockArray = ResourceDescriptorHeap[arrayIndex];
    SamplerState anisotropicWrap = SamplerDescriptorHeap[SamplerAnisotropicWrap];
    return blockArray.Sample(anisotropicWrap, float3(uv, layer));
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
    TerrainUv surface = DecodeTerrainUv(input.TexCoord);
    if (SampleBlockArray(g_Terrain.AlbedoIndex, surface.Layer, surface.Uv).a < AlphaCutoff)
    {
        discard;
    }
}

float4 SampleBlockArrayGrad(uint arrayIndex, float layer, float2 uv, float2 uvDx, float2 uvDy)
{
    Texture2DArray<float4> blockArray = ResourceDescriptorHeap[arrayIndex];
    SamplerState anisotropicWrap = SamplerDescriptorHeap[SamplerAnisotropicWrap];
    return blockArray.SampleGrad(anisotropicWrap, float3(uv, layer), uvDx, uvDy);
}

float2 TraceTerrainParallax(TerrainUv surface, float3 v, float3 tangent, float3 bitangent, float3 normal)
{
    Texture2DArray<float4> normalArray = ResourceDescriptorHeap[g_Terrain.NormalIndex];
    SamplerState anisotropicWrap = SamplerDescriptorHeap[SamplerAnisotropicWrap];
    float3 viewTangent = float3(dot(v, tangent), dot(v, bitangent), dot(v, normal));
    return TraceParallaxOcclusion(
        normalArray,
        anisotropicWrap,
        surface.Layer,
        surface.Uv,
        viewTangent,
        g_Terrain.ParallaxDepth,
        ParallaxMinSteps,
        ParallaxMaxSteps);
}

float4 PSMain(TerrainVaryings input) : SV_Target
{
    TerrainUv surface = DecodeTerrainUv(input.TexCoord);
    float2 uvDx = ddx(surface.Uv);
    float2 uvDy = ddy(surface.Uv);
    float alpha = SampleBlockArrayGrad(g_Terrain.AlbedoIndex, surface.Layer, surface.Uv, uvDx, uvDy).a;
    uint flags = g_Terrain.MaterialFlags;

    float3 geometricNormal = normalize(input.Normal);
    float3 tangent;
    float3 bitangent;
    CalculateCotangentFrame(geometricNormal, input.WorldPosition, surface.Uv, tangent, bitangent);
    float3 v = normalize(g_Frame.CameraPosition - input.WorldPosition);

    float2 uv = surface.Uv;
    if ((flags & MaterialParallax) != 0)
    {
        uv = TraceTerrainParallax(surface, v, tangent, bitangent, geometricNormal);
    }

    float3 albedo = SampleBlockArrayGrad(g_Terrain.AlbedoIndex, surface.Layer, uv, uvDx, uvDy).rgb;

    float3 n = geometricNormal;
    float ao = 1.0;
    if ((flags & (MaterialNormalMap | MaterialAmbientOcclusionMap)) != 0)
    {
        LabPbrNormal decoded = DecodeLabPbrNormal(SampleBlockArrayGrad(g_Terrain.NormalIndex, surface.Layer, uv, uvDx, uvDy));
        if ((flags & MaterialNormalMap) != 0)
        {
            float3 tangentNormal = decoded.Normal;
            tangentNormal.xy *= g_Terrain.NormalStrength;
            tangentNormal = normalize(tangentNormal);
            n = normalize(tangent * tangentNormal.x + bitangent * tangentNormal.y + geometricNormal * tangentNormal.z);
        }

        if ((flags & MaterialAmbientOcclusionMap) != 0)
        {
            ao = saturate(lerp(1.0, decoded.AmbientOcclusion, g_Terrain.AmbientOcclusionStrength));
        }
    }

    float roughness = DefaultRoughness;
    float3 f0 = DefaultF0.xxx;
    float metallic = 0.0;
    float emission = 0.0;
    if ((flags & MaterialSpecularMap) != 0)
    {
        LabPbrSpecular specular = DecodeLabPbrSpecular(SampleBlockArrayGrad(g_Terrain.SpecularIndex, surface.Layer, uv, uvDx, uvDy), albedo);
        roughness = specular.PerceptualRoughness;
        f0 = specular.F0;
        metallic = specular.Metallic;
        emission = specular.Emission;
    }

    roughness = SpecularAntiAliasing(n, clamp(roughness, MinRoughness, 1.0));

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
            geometricNormal,
            v,
            albedo,
            f0,
            metallic,
            roughness,
            ao,
            g_Frame.IrradianceIndex,
            g_Frame.PrefilterIndex,
            g_Frame.DfgIndex,
            g_Frame.PrefilterMaxMip) * g_Frame.IblExposureScale;
    }
    else
    {
        ambient = AmbientFallback(albedo, ao);
    }

    OccupancyClipmap clipmap = CreateOccupancyClipmap(
        g_Frame.OccupancyIndex,
        g_Frame.OccupancyLevelCount,
        g_Frame.OccupancyLevel0,
        g_Frame.OccupancyLevel1,
        g_Frame.OccupancyLevel2);
    ambient *= EvaluateSkyVisibility(clipmap, input.WorldPosition, geometricNormal, uint2(input.Position.xy), g_Frame.FrameIndex);

    if ((flags & MaterialScreenOcclusion) != 0)
    {
        Texture2D<float> screenOcclusion = ResourceDescriptorHeap[g_Terrain.ScreenOcclusionIndex];
        ambient *= screenOcclusion.Load(int3(input.Position.xy, 0));
    }

    if (alpha < AlphaCutoff)
    {
        discard;
    }

    float3 emitted = albedo * emission * BlockEmissionLuminance * g_Frame.PreExposure;
    return float4(min(ambient + lo + emitted, HalfPrecisionSceneCeiling), 1.0);
}
