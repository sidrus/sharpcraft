#include "Common/Bindless.hlsli"
#include "Common/Math.hlsli"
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

struct StaticMeshVaryings
{
    float4 Position : SV_Position;
    float3 Normal : TEXCOORD0;
    float2 TexCoord : TEXCOORD1;
};

StaticMeshVaryings VSMain(uint vertexId : SV_VertexID)
{
    ByteAddressBuffer vertices = ResourceDescriptorHeap[g_StaticMesh.VertexBufferIndex];
    uint offset = vertexId * StaticMeshVertexStride;

    float3 position = asfloat(vertices.Load3(offset));
    float2 uv = asfloat(vertices.Load2(offset + StaticMeshUvByteOffset));
    float3 normal = asfloat(vertices.Load3(offset + StaticMeshNormalByteOffset));

    StaticMeshVaryings output;
    output.Position = mul(float4(position + g_StaticMesh.Position, 1.0), g_Frame.ViewProjection);
    output.Normal = normalize(normal);
    output.TexCoord = uv;
    return output;
}

float4 PSMain(StaticMeshVaryings input) : SV_Target
{
    Texture2D<float4> baseColor = ResourceDescriptorHeap[g_StaticMesh.TextureIndex];
    SamplerState pointClamp = SamplerDescriptorHeap[SamplerPointClamp];
    float4 texColor = baseColor.Sample(pointClamp, input.TexCoord);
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

void PSPrepass(StaticMeshVaryings input)
{
}
