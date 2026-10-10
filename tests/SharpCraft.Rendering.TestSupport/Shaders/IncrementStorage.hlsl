#include "Common/Bindless.hlsli"

struct IncrementStorageConstants
{
    uint TextureIndex;
    uint Width;
    uint Height;
};

PASS_CONSTANTS(IncrementStorageConstants, Constants);

[numthreads(8, 8, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Constants.Width || id.y >= Constants.Height)
    {
        return;
    }

    RWTexture2D<float> texture = ResourceDescriptorHeap[Constants.TextureIndex];
    texture[id.xy] = texture[id.xy] + 1.0;
}
