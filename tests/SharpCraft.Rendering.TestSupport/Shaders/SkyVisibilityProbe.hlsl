#include "Common/Bindless.hlsli"
#include "Common/SkyVisibility.hlsli"

struct SkyVisibilityProbeConstants
{
    float4 Level0;
    float4 Level1;
    float4 Level2;
    float3 Position;
    uint BufferIndex;
    float3 Direction;
    uint LevelCount;
    uint2 Pixel;
    uint FrameIndex;
    uint OutputIndex;
};

CONSTANT_BUFFER(SkyVisibilityProbeConstants, g_Probe);

OccupancyClipmap CreateProbeClipmap()
{
    return CreateOccupancyClipmap(g_Probe.BufferIndex, g_Probe.LevelCount, g_Probe.Level0, g_Probe.Level1, g_Probe.Level2);
}

void StoreResult(float4 value)
{
    RWByteAddressBuffer output = ResourceDescriptorHeap[g_Probe.OutputIndex];
    output.Store4(0, asuint(value));
}

[numthreads(1, 1, 1)]
void CSTrace()
{
    StoreResult(float4(TraceOccupancy(CreateProbeClipmap(), g_Probe.Position, g_Probe.Direction), 0.0, 0.0, 0.0));
}

[numthreads(1, 1, 1)]
void CSVisibility()
{
    StoreResult(EvaluateSkyVisibility(CreateProbeClipmap(), g_Probe.Position, g_Probe.Direction, g_Probe.Pixel, g_Probe.FrameIndex).xxxx);
}
