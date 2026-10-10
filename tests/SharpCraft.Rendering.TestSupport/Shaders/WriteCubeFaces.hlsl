#include "Common/Bindless.hlsli"

struct WriteCubeFacesConstants
{
    uint OutputIndex;
    uint Size;
};

PASS_CONSTANTS(WriteCubeFacesConstants, Constants);

static const uint FaceCount = 6;

[numthreads(8, 8, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Constants.Size || id.y >= Constants.Size || id.z >= FaceCount)
    {
        return;
    }

    RWTexture2DArray<float4> output = ResourceDescriptorHeap[Constants.OutputIndex];
    output[id] = float4(id.z, 0.0f, 0.0f, 1.0f);
}
