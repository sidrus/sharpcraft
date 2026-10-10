#include "Common/Bindless.hlsli"

struct CopyTextureConstants
{
    uint SourceIndex;
    uint OutputIndex;
    uint Width;
    uint Height;
};

PASS_CONSTANTS(CopyTextureConstants, Constants);

[numthreads(8, 8, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Constants.Width || id.y >= Constants.Height)
    {
        return;
    }

    Texture2D<float4> source = ResourceDescriptorHeap[Constants.SourceIndex];
    RWTexture2D<float4> output = ResourceDescriptorHeap[Constants.OutputIndex];
    output[id.xy] = source.Load(int3(id.xy, 0));
}
