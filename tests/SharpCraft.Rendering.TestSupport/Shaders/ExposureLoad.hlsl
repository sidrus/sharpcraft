#include "Common/Bindless.hlsli"
#include "Common/Exposure.hlsli"

struct ExposureLoadConstants
{
    uint ExposureIndex;
    uint OutputIndex;
};

PASS_CONSTANTS(ExposureLoadConstants, Constants);

[numthreads(1, 1, 1)]
void CSMain()
{
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store(0, asuint(LoadExposure(Constants.ExposureIndex)));
}
