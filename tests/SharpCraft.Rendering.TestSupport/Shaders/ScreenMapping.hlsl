#include "Common/Bindless.hlsli"
#include "Common/Screen.hlsli"

struct ScreenMappingConstants
{
    float2 Uv;
    uint OutputIndex;
};

PASS_CONSTANTS(ScreenMappingConstants, Constants);

[numthreads(1, 1, 1)]
void CSMain()
{
    float2 ndc = ScreenUvToNdc(Constants.Uv);
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(float4(NdcToScreenUv(ndc), ndc)));
}
