#include "Common/Bindless.hlsli"
#include "Common/Samplers.hlsli"

struct SampleCubeConstants
{
    uint SourceIndex;
    uint OutputIndex;
    float Level;
};

PASS_CONSTANTS(SampleCubeConstants, Constants);

static const uint FaceCount = 6;

static const float3 FaceDirections[FaceCount] =
{
    float3(1.0f, 0.0f, 0.0f),
    float3(-1.0f, 0.0f, 0.0f),
    float3(0.0f, 1.0f, 0.0f),
    float3(0.0f, -1.0f, 0.0f),
    float3(0.0f, 0.0f, 1.0f),
    float3(0.0f, 0.0f, -1.0f)
};

[numthreads(FaceCount, 1, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    TextureCube<float4> source = ResourceDescriptorHeap[Constants.SourceIndex];
    SamplerState filter = SamplerDescriptorHeap[SamplerPointClamp];
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(id.x * 16, asuint(source.SampleLevel(filter, FaceDirections[id.x], Constants.Level)));
}
