#include "Common/Bindless.hlsli"

struct StoreConstantConstants
{
    uint OutputIndex;
    uint Value;
};

PASS_CONSTANTS(StoreConstantConstants, Constants);

[numthreads(1, 1, 1)]
void CSMain()
{
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store(0, Constants.Value);
}
