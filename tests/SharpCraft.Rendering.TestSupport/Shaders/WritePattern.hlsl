#include "Common/Bindless.hlsli"

struct WritePatternConstants
{
    uint OutputIndex;
    uint Width;
    uint Height;
    float Offset;
};

PASS_CONSTANTS(WritePatternConstants, Constants);

[numthreads(8, 8, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Constants.Width || id.y >= Constants.Height)
    {
        return;
    }

    RWTexture2D<float4> output = ResourceDescriptorHeap[Constants.OutputIndex];
    output[id.xy] = float4(id.x + Constants.Offset, id.y + Constants.Offset, id.x * id.y, 1.0);
}
