#include "Common/Bindless.hlsli"
#include "Common/Samplers.hlsli"
#include "Common/Lighting.hlsli"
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

static const float DefaultRoughness = 0.7;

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

float4 PSMain(TerrainVaryings input) : SV_Target
{
    float4 texColor = SampleMaterial(g_Terrain.AlbedoIndex, input.TexCoord);
    if (texColor.a < 0.1)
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
        lo += CalcPbrLighting(l, v, n, f0, albedo, metallic, roughness, sunRadiance);
    }

    float3 ambient = AmbientFallback(albedo, ao);

    return float4(ambient + lo, 1.0);
}
