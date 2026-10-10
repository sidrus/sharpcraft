#include "Common/Bindless.hlsli"
#include "Common/HiZTrace.hlsli"

struct HiZTraceProbeConstants
{
    float3 Start;
    float Near;
    float3 End;
    float Thickness;
    float2 BaseSize;
    uint MipCount;
    uint MaxIterations;
    uint HiZIndex;
    uint OutputIndex;
};

PASS_CONSTANTS(HiZTraceProbeConstants, g_Probe);

[numthreads(1, 1, 1)]
void CSMain()
{
    Texture2D<float> hiZ = ResourceDescriptorHeap[g_Probe.HiZIndex];
    HiZHit hit = TraceHiZ(hiZ, g_Probe.MipCount, g_Probe.BaseSize, g_Probe.Start, g_Probe.End, g_Probe.Near, g_Probe.Thickness, g_Probe.MaxIterations);
    RWByteAddressBuffer output = ResourceDescriptorHeap[g_Probe.OutputIndex];
    output.Store4(0, asuint(float4(hit.Uv, hit.Depth, (float)hit.Found)));
}
