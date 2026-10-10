#include "Common/Bindless.hlsli"
#include "Common/Ibl.hlsli"
#include "Shared/IblSkyCaptureConstants.hlsli"

PASS_CONSTANTS(IblSkyCaptureConstants, g_Capture);

[numthreads(8, 8, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= g_Capture.Size || id.y >= g_Capture.Size)
    {
        return;
    }

    float2 uv = (float2(id.xy) + 0.5) / float(g_Capture.Size);
    float3 direction = CubeDirection(id.z, uv);
    float3 radiance = CaptureSkyRadiance(direction, g_Capture.ToSun, g_Capture.SunColor, g_Capture.MieG, g_Capture.SunIlluminance, g_Capture.NightSkyLuminance);

    RWTexture2DArray<float4> output = ResourceDescriptorHeap[g_Capture.OutputIndex];
    output[id] = float4(radiance, 1.0);
}
