#include "Common/Bindless.hlsli"
#include "Common/LocalExposure.hlsli"

struct BaseLayerSampleConstants
{
    float2 Uv;
    uint RegionIndex;
    uint OutputIndex;
};

PASS_CONSTANTS(BaseLayerSampleConstants, Constants);

[numthreads(1, 1, 1)]
void CSMain()
{
    float value = SampleBaseLayer(Constants.RegionIndex, Constants.Uv);
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(float4(value, 0.0, 0.0, 0.0)));
}
