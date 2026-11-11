#include "Common/Bindless.hlsli"
#include "Shared/HiZConstants.hlsli"

PASS_CONSTANTS(HiZConstants, g_HiZ);

bool IsOutside(uint2 texel)
{
    return texel.x >= g_HiZ.DestinationWidth || texel.y >= g_HiZ.DestinationHeight;
}

uint LastSourceTexel(uint texel, uint destinationSize, uint sourceSize)
{
    uint widened = texel == destinationSize - 1 && (sourceSize & 1u) == 1u ? 1u : 0u;
    return min(2u * texel + 1u + widened, sourceSize - 1u);
}

[numthreads(8, 8, 1)]
void CSCopy(uint3 id : SV_DispatchThreadID)
{
    if (IsOutside(id.xy))
    {
        return;
    }

    Texture2D<float> depth = ResourceDescriptorHeap[g_HiZ.SourceIndex];
    RWTexture2D<float> output = ResourceDescriptorHeap[g_HiZ.DestinationIndex];
    output[id.xy] = depth.Load(int3(id.xy, 0));
}

[numthreads(8, 8, 1)]
void CSReduce(uint3 id : SV_DispatchThreadID)
{
    if (IsOutside(id.xy))
    {
        return;
    }

    RWTexture2D<float> source = ResourceDescriptorHeap[g_HiZ.SourceIndex];
    uint2 first = id.xy * 2u;
    uint2 last = uint2(
        LastSourceTexel(id.x, g_HiZ.DestinationWidth, g_HiZ.SourceWidth),
        LastSourceTexel(id.y, g_HiZ.DestinationHeight, g_HiZ.SourceHeight));
    float nearest = 0.0;
    for (uint y = first.y; y <= last.y; y++)
    {
        for (uint x = first.x; x <= last.x; x++)
        {
            nearest = max(nearest, source[uint2(x, y)]);
        }
    }

    RWTexture2D<float> output = ResourceDescriptorHeap[g_HiZ.DestinationIndex];
    output[id.xy] = nearest;
}
