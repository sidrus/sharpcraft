#include "Common/Bindless.hlsli"
#include "Common/Samplers.hlsli"
#include "Shared/ImGuiConstants.hlsli"

PASS_CONSTANTS(ImGuiConstants, g_ImGui);

static const uint ImDrawVertStride = 20;

struct VSOutput
{
    float4 Position : SV_Position;
    float2 Uv : TEXCOORD0;
    float4 Color : COLOR0;
};

float4 UnpackRgba8(uint packed)
{
    return float4(packed & 0xFF, (packed >> 8) & 0xFF, (packed >> 16) & 0xFF, packed >> 24) / 255.0;
}

VSOutput VSMain(uint vertexId : SV_VertexID)
{
    ByteAddressBuffer vertices = ResourceDescriptorHeap[g_ImGui.VertexBufferIndex];
    uint offset = g_ImGui.VertexByteOffset + vertexId * ImDrawVertStride;

    VSOutput output;
    output.Position = float4(asfloat(vertices.Load2(offset)) * g_ImGui.Scale + g_ImGui.Translate, 0, 1);
    output.Uv = asfloat(vertices.Load2(offset + 8));
    output.Color = UnpackRgba8(vertices.Load(offset + 16));
    return output;
}

float4 PSMain(VSOutput input) : SV_Target
{
    Texture2D<float4> image = ResourceDescriptorHeap[g_ImGui.TextureIndex];
    SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
    return input.Color * image.Sample(linearClamp, input.Uv);
}
