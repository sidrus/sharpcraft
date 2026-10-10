#include "Common/Bindless.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Shared/CopyConstants.hlsli"

PASS_CONSTANTS(CopyConstants, g_Copy);

float4 PSMain(FullscreenVaryings input) : SV_Target
{
    Texture2D<float4> source = ResourceDescriptorHeap[g_Copy.SourceIndex];
    return source.Load(int3(input.Position.xy, 0));
}
