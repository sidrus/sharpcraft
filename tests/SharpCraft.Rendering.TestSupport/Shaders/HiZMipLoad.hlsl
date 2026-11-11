#include "Common/Bindless.hlsli"

struct HiZMipLoadConstants
{
    uint SourceIndex;
    uint OutputIndex;
    uint Mip;
    uint Width;
    uint Height;
};

PASS_CONSTANTS(HiZMipLoadConstants, g_Load);

[numthreads(8, 8, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= g_Load.Width || id.y >= g_Load.Height)
    {
        return;
    }

    Texture2D<float> source = ResourceDescriptorHeap[g_Load.SourceIndex];
    RWTexture2D<float> output = ResourceDescriptorHeap[g_Load.OutputIndex];
    output[id.xy] = source.Load(int3(id.xy, g_Load.Mip));
}
