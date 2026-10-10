#include "Common/Bindless.hlsli"

struct ReadBufferConstants
{
    uint SourceIndex;
    uint OutputIndex;
    uint Count;
};

PASS_CONSTANTS(ReadBufferConstants, Constants);

[numthreads(64, 1, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Constants.Count)
    {
        return;
    }

    ByteAddressBuffer source = ResourceDescriptorHeap[Constants.SourceIndex];
    RWTexture2D<float4> output = ResourceDescriptorHeap[Constants.OutputIndex];
    output[uint2(id.x, 0)] = asfloat(source.Load4(id.x * 16));
}
