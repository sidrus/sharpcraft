#include "Common/Bindless.hlsli"
#include "Shared/IblDownsampleConstants.hlsli"

PASS_CONSTANTS(IblDownsampleConstants, g_Downsample);

[numthreads(8, 8, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= g_Downsample.Size || id.y >= g_Downsample.Size)
    {
        return;
    }

    Texture2DArray<float4> source = ResourceDescriptorHeap[g_Downsample.SourceIndex];
    uint2 texel = id.xy * 2;
    float4 sum = source.Load(int4(texel, id.z, 0))
        + source.Load(int4(texel + uint2(1, 0), id.z, 0))
        + source.Load(int4(texel + uint2(0, 1), id.z, 0))
        + source.Load(int4(texel + uint2(1, 1), id.z, 0));

    RWTexture2DArray<float4> output = ResourceDescriptorHeap[g_Downsample.OutputIndex];
    output[id] = sum * 0.25;
}
