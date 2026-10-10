#include "Common/Bindless.hlsli"
#include "Shared/FrameConstants.hlsli"

struct MatrixOrderConstants
{
    float3 Vector;
    uint OutputIndex;
};

PASS_CONSTANTS(MatrixOrderConstants, Constants);
CONSTANT_BUFFER(FrameConstants, g_Frame);

[numthreads(1, 1, 1)]
void CSMain()
{
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(mul(float4(Constants.Vector, 1.0f), g_Frame.ViewProjection)));
}
