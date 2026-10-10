#include "Common/Bindless.hlsli"

struct WriteBufferConstants
{
    uint OutputIndex;
    uint Count;
    float Seed;
};

PASS_CONSTANTS(WriteBufferConstants, Constants);

[numthreads(64, 1, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Constants.Count)
    {
        return;
    }

    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(id.x * 16, asuint(float4(id.x, id.x * 2.0f, Constants.Seed, Constants.Seed + id.x)));
}
