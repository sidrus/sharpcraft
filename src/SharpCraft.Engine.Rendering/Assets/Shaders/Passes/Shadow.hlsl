#include "Common/Bindless.hlsli"
#include "Shared/ShadowCasterConstants.hlsli"
#include "Shared/ShadowViewConstants.hlsli"

PASS_CONSTANTS(ShadowCasterConstants, g_Caster);
CONSTANT_BUFFER(ShadowViewConstants, g_ShadowView);

static const uint ShadowVertexStride = 32;

float4 VSMain(uint vertexId : SV_VertexID) : SV_Position
{
    ByteAddressBuffer vertices = ResourceDescriptorHeap[g_Caster.VertexBufferIndex];
    float3 position = asfloat(vertices.Load3(vertexId * ShadowVertexStride));
    float3 worldPosition = position + g_Caster.ChunkOrigin;
    return mul(float4(worldPosition, 1.0), g_ShadowView.ViewProjection);
}

void PSMain()
{
}
