#include "Common/Bindless.hlsli"
#include "Common/Shadows.hlsli"

struct PenumbraConstants
{
    float DepthDelta;
    float DepthRange;
    float PenumbraScale;
    float TexelSize;
    uint OutputIndex;
};

PASS_CONSTANTS(PenumbraConstants, Constants);

[numthreads(1, 1, 1)]
void CSMain()
{
    float radius = PenumbraRadiusTexels(Constants.DepthDelta, Constants.DepthRange, Constants.PenumbraScale, Constants.TexelSize);
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(float4(radius, 0.0, 0.0, 0.0)));
}
