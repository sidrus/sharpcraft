#include "Common/Bindless.hlsli"
#include "Common/Math.hlsli"
#include "Common/Prepass.hlsli"
#include "Common/Samplers.hlsli"
#include "Shared/FrameConstants.hlsli"
#include "Shared/StaticMeshConstants.hlsli"

PASS_CONSTANTS(StaticMeshConstants, g_StaticMesh);
CONSTANT_BUFFER(FrameConstants, g_Frame);

static const uint StaticMeshVertexStride = 32;
static const uint StaticMeshUvByteOffset = 12;
static const uint StaticMeshNormalByteOffset = 20;

static const float StaticMeshAlphaCutoff = 0.5;
static const float StaticMeshAmbient = 0.30;
static const float StaticMeshSunFactor = 0.8;
static const float StaticMeshGlowStart = 0.58;
static const float StaticMeshGlowEnd = 0.85;
static const float StaticMeshGlowStrength = 4.0;

static const float StaticMeshRoughness = 0.7;

struct StaticMeshVaryings
{
    float4 Position : SV_Position;
    float3 Normal : TEXCOORD0;
    float2 TexCoord : TEXCOORD1;
    float3 WorldPosition : TEXCOORD2;
};

StaticMeshVaryings VSMain(uint vertexId : SV_VertexID)
{
    ByteAddressBuffer vertices = ResourceDescriptorHeap[g_StaticMesh.VertexBufferIndex];
    uint offset = vertexId * StaticMeshVertexStride;

    float3 position = asfloat(vertices.Load3(offset));
    float2 uv = asfloat(vertices.Load2(offset + StaticMeshUvByteOffset));
    float3 normal = asfloat(vertices.Load3(offset + StaticMeshNormalByteOffset));

    float3 worldPosition = position + g_StaticMesh.Position;

    StaticMeshVaryings output;
    output.Position = mul(float4(worldPosition, 1.0), g_Frame.ViewProjection);
    output.Normal = normalize(normal);
    output.TexCoord = uv;
    output.WorldPosition = worldPosition;
    return output;
}

float4 SampleBaseColor(float2 uv)
{
    Texture2D<float4> baseColor = ResourceDescriptorHeap[g_StaticMesh.TextureIndex];
    SamplerState pointClamp = SamplerDescriptorHeap[SamplerPointClamp];
    return baseColor.Sample(pointClamp, uv);
}

float4 PSMain(StaticMeshVaryings input) : SV_Target
{
    float4 texColor = SampleBaseColor(input.TexCoord);
    if (texColor.a < StaticMeshAlphaCutoff)
    {
        discard;
    }

    float3 albedo = texColor.rgb;
    float3 n = normalize(input.Normal);
    float ndl = max(dot(n, normalize(-g_Frame.SunDirection)), 0.0);
    float3 sunRadiance = g_Frame.SunColor * g_Frame.SunIlluminance;
    float3 lit = albedo * (StaticMeshAmbient + sunRadiance * ndl * StaticMeshSunFactor);

    float glow = smoothstep(StaticMeshGlowStart, StaticMeshGlowEnd, input.TexCoord.y);
    float3 emission = albedo * glow * StaticMeshGlowStrength;

    return float4(min(lit + emission, HalfPrecisionSceneCeiling), 1.0);
}

PrepassOutput PSPrepass(StaticMeshVaryings input)
{
    if (SampleBaseColor(input.TexCoord).a < StaticMeshAlphaCutoff)
    {
        discard;
    }

    float2 velocity = CalculateVelocity(input.WorldPosition, g_Frame.UnjitteredViewProjection, g_Frame.PreviousViewProjection);
    return CreatePrepassOutput(normalize(input.Normal), StaticMeshRoughness, velocity);
}
