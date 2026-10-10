#include "Common/Bindless.hlsli"
#include "Common/Shadows.hlsli"
#include "Shared/FrameConstants.hlsli"

struct CascadeSelectionConstants
{
    float3 WorldPosition;
    uint OutputIndex;
};

PASS_CONSTANTS(CascadeSelectionConstants, Constants);
CONSTANT_BUFFER(FrameConstants, g_Frame);

[numthreads(1, 1, 1)]
void CSMain()
{
    uint layer = SelectShadowCascade(Constants.WorldPosition, g_Frame.View, g_Frame.CascadeSplits, g_Frame.CascadeCount);
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(float4(float(layer), 0.0, 0.0, 0.0)));
}
