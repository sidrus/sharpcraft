#include "Common/Bindless.hlsli"
#include "Common/Samplers.hlsli"
#include "Common/Parallax.hlsli"

struct ParallaxProbeConstants
{
    float3 PositionOrigin;
    float Depth;
    float3 PositionPerPixelX;
    uint HeightIndex;
    float3 PositionPerPixelY;
    float Layer;
    float3 Normal;
    uint MinSteps;
    float3 ViewTangent;
    uint MaxSteps;
    float2 UvOrigin;
    float2 UvPerPixelX;
    float2 UvPerPixelY;
};

struct CotangentFrameTargets
{
    float4 Tangent : SV_Target0;
    float4 Bitangent : SV_Target1;
};

CONSTANT_BUFFER(ParallaxProbeConstants, g_Probe);

float3 CalculateProbePosition(float2 pixel)
{
    return g_Probe.PositionOrigin + g_Probe.PositionPerPixelX * pixel.x + g_Probe.PositionPerPixelY * pixel.y;
}

float2 CalculateProbeUv(float2 pixel)
{
    return g_Probe.UvOrigin + g_Probe.UvPerPixelX * pixel.x + g_Probe.UvPerPixelY * pixel.y;
}

float4 VSMain(uint vertexId : SV_VertexID) : SV_Position
{
    float2 corner = float2((vertexId << 1) & 2, vertexId & 2);
    return float4(corner * float2(2.0f, -2.0f) + float2(-1.0f, 1.0f), 0.0f, 1.0f);
}

CotangentFrameTargets PSFrame(float4 position : SV_Position)
{
    CotangentFrameTargets targets;
    float3 tangent;
    float3 bitangent;
    CalculateCotangentFrame(g_Probe.Normal, CalculateProbePosition(position.xy), CalculateProbeUv(position.xy), tangent, bitangent);
    targets.Tangent = float4(tangent, 0.0f);
    targets.Bitangent = float4(bitangent, 0.0f);
    return targets;
}

float4 PSTrace(float4 position : SV_Position) : SV_Target
{
    Texture2DArray<float4> normalMap = ResourceDescriptorHeap[g_Probe.HeightIndex];
    SamplerState pointClamp = SamplerDescriptorHeap[SamplerPointClamp];
    float2 uv = TraceParallaxOcclusion(normalMap, pointClamp, g_Probe.Layer, CalculateProbeUv(position.xy), g_Probe.ViewTangent, g_Probe.Depth, g_Probe.MinSteps, g_Probe.MaxSteps);
    return float4(uv, 0.0f, 0.0f);
}
