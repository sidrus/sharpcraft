#include "Common/Bindless.hlsli"

struct LoadArrayTexelConstants
{
    uint SourceIndex;
    uint OutputIndex;
    uint Layer;
    uint Mip;
    uint Size;
    uint FirstTexel;
};

PASS_CONSTANTS(LoadArrayTexelConstants, Constants);

[numthreads(8, 8, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Constants.Size || id.y >= Constants.Size)
    {
        return;
    }

    Texture2DArray<float4> source = ResourceDescriptorHeap[Constants.SourceIndex];
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4((Constants.FirstTexel + (id.y * Constants.Size) + id.x) * 16, asuint(source.Load(int4(id.x, id.y, Constants.Layer, Constants.Mip))));
}
