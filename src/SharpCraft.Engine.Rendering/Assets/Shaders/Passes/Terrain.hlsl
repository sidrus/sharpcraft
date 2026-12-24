#include "Common/Bindless.hlsli"
#include "Common/Samplers.hlsli"
#include "Common/Lighting.hlsli"
#include "Common/Shadows.hlsli"
#include "Common/Clusters.hlsli"
#include "Common/Ibl.hlsli"
#include "Common/LabPbr.hlsli"
#include "Common/Parallax.hlsli"
#include "Common/Prepass.hlsli"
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
static const uint MaterialContactShadows = 32;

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
    uint SamplerSlot;
};

struct TerrainFrame
{
    float3 Normal;
    float3 Tangent;
    float3 Bitangent;
};

struct TerrainSurface
{
    float3 Normal;
    float PerceptualRoughness;
    float AmbientOcclusion;
    float3 F0;
    float Metallic;
    float Emission;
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
    float verticalClamp = floor(encoded.y * 0.5 + 0.25);
    decoded.Uv = float2(encoded.x - 2.0 * decoded.Layer, encoded.y - 2.0 * verticalClamp);
    decoded.SamplerSlot = verticalClamp > 0.0 ? SamplerAnisotropicWrapClampV : SamplerAnisotropicWrap;
    return decoded;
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

float4 SampleBlockArrayGrad(uint arrayIndex, TerrainUv surface, float2 uvDx, float2 uvDy)
{
    Texture2DArray<float4> blockArray = ResourceDescriptorHeap[arrayIndex];
    SamplerState blockSampler = SamplerDescriptorHeap[surface.SamplerSlot];
    return blockArray.SampleGrad(blockSampler, float3(surface.Uv, surface.Layer), uvDx, uvDy);
}

TerrainSurface EvaluateTerrainSurface(TerrainUv surface, float2 uvDx, float2 uvDy, TerrainFrame frame, float3 albedo)
{
    uint flags = g_Terrain.MaterialFlags;

    TerrainSurface result;
    result.Normal = frame.Normal;
    result.AmbientOcclusion = 1.0;
    if ((flags & (MaterialNormalMap | MaterialAmbientOcclusionMap)) != 0)
    {
        LabPbrNormal decoded = DecodeLabPbrNormal(SampleBlockArrayGrad(g_Terrain.NormalIndex, surface, uvDx, uvDy));
        if ((flags & MaterialNormalMap) != 0)
        {
            float3 tangentNormal = decoded.Normal;
            tangentNormal.xy *= g_Terrain.NormalStrength;
            tangentNormal = normalize(tangentNormal);
            result.Normal = normalize(frame.Tangent * tangentNormal.x + frame.Bitangent * tangentNormal.y + frame.Normal * tangentNormal.z);
        }

        if ((flags & MaterialAmbientOcclusionMap) != 0)
        {
            result.AmbientOcclusion = saturate(lerp(1.0, decoded.AmbientOcclusion, g_Terrain.AmbientOcclusionStrength));
        }
    }

    float roughness = DefaultRoughness;
    result.F0 = DefaultF0.xxx;
    result.Metallic = 0.0;
    result.Emission = 0.0;
    if ((flags & MaterialSpecularMap) != 0)
    {
        LabPbrSpecular specular = DecodeLabPbrSpecular(SampleBlockArrayGrad(g_Terrain.SpecularIndex, surface, uvDx, uvDy), albedo);
        roughness = specular.PerceptualRoughness;
        result.F0 = specular.F0;
        result.Metallic = specular.Metallic;
        result.Emission = specular.Emission;
    }

    result.PerceptualRoughness = SpecularAntiAliasing(result.Normal, clamp(roughness, MinRoughness, 1.0));
    return result;
}

TerrainFrame CreateTerrainFrame(TerrainVaryings input, float2 uv)
{
    TerrainFrame frame;
    frame.Normal = normalize(input.Normal);
    CalculateCotangentFrame(frame.Normal, input.WorldPosition, uv, frame.Tangent, frame.Bitangent);
    return frame;
}

PrepassOutput PSDepthPrepass(TerrainVaryings input)
{
    TerrainUv surface = DecodeTerrainUv(input.TexCoord);
    float2 uvDx = ddx(surface.Uv);
    float2 uvDy = ddy(surface.Uv);
    float4 albedo = SampleBlockArrayGrad(g_Terrain.AlbedoIndex, surface, uvDx, uvDy);
    TerrainSurface material = EvaluateTerrainSurface(surface, uvDx, uvDy, CreateTerrainFrame(input, surface.Uv), albedo.rgb);
    float2 velocity = CalculateVelocity(input.WorldPosition, g_Frame.UnjitteredViewProjection, g_Frame.PreviousViewProjection);
    if (albedo.a < AlphaCutoff)
    {
        discard;
    }

    return CreatePrepassOutput(material.Normal, material.PerceptualRoughness, velocity);
}

float2 TraceTerrainParallax(TerrainUv surface, float3 v, float3 tangent, float3 bitangent, float3 normal)
{
    Texture2DArray<float4> normalArray = ResourceDescriptorHeap[g_Terrain.NormalIndex];
    SamplerState blockSampler = SamplerDescriptorHeap[surface.SamplerSlot];
    float3 viewTangent = float3(dot(v, tangent), dot(v, bitangent), dot(v, normal));
    return TraceParallaxOcclusion(
        normalArray,
        blockSampler,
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
    float alpha = SampleBlockArrayGrad(g_Terrain.AlbedoIndex, surface, uvDx, uvDy).a;
    uint flags = g_Terrain.MaterialFlags;

    TerrainFrame frame = CreateTerrainFrame(input, surface.Uv);
    float3 geometricNormal = frame.Normal;
    float3 v = normalize(g_Frame.CameraPosition - input.WorldPosition);

    TerrainUv shifted = surface;
    if ((flags & MaterialParallax) != 0)
    {
        shifted.Uv = TraceTerrainParallax(surface, v, frame.Tangent, frame.Bitangent, geometricNormal);
    }

    float3 albedo = SampleBlockArrayGrad(g_Terrain.AlbedoIndex, shifted, uvDx, uvDy).rgb;
    TerrainSurface material = EvaluateTerrainSurface(shifted, uvDx, uvDy, frame, albedo);
    float3 n = material.Normal;
    float roughness = material.PerceptualRoughness;
    float ao = material.AmbientOcclusion;
    float3 f0 = material.F0;
    float metallic = material.Metallic;
    float emission = material.Emission;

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

        float sunVisibility = 1.0 - shadow;
        if ((flags & MaterialContactShadows) != 0)
        {
            Texture2D<float> contactShadows = ResourceDescriptorHeap[g_Terrain.ContactShadowIndex];
            sunVisibility *= contactShadows.Load(int3(input.Position.xy, 0));
        }

        lo += sunVisibility * CalcPbrLighting(l, v, n, f0, albedo, metallic, roughness, sunRadiance);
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
