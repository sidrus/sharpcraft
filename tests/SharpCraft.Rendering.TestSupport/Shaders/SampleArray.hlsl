#include "Common/Bindless.hlsli"
#include "Common/Samplers.hlsli"

struct SampleArrayConstants
{
    uint SourceIndex;
    uint OutputIndex;
    uint LayerCount;
};

PASS_CONSTANTS(SampleArrayConstants, Constants);

[numthreads(64, 1, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Constants.LayerCount)
    {
        return;
    }

    Texture2DArray<float4> source = ResourceDescriptorHeap[Constants.SourceIndex];
    SamplerState filter = SamplerDescriptorHeap[SamplerPointClamp];
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(id.x * 16, asuint(source.SampleLevel(filter, float3(0.5f, 0.5f, id.x), 0.0f)));
}
