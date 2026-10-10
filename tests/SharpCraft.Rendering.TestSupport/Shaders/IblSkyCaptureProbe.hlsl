#include "Common/Bindless.hlsli"
#include "Common/Ibl.hlsli"

struct IblSkyCaptureProbeConstants
{
    float3 ViewDirection;
    uint OutputIndex;
    float3 ToSun;
    float MieG;
    float3 SunColor;
    float SunIlluminance;
    float NightSkyLuminance;
};

PASS_CONSTANTS(IblSkyCaptureProbeConstants, Constants);

[numthreads(1, 1, 1)]
void CSMain()
{
    float3 radiance = CaptureSkyRadiance(Constants.ViewDirection, Constants.ToSun, Constants.SunColor, Constants.MieG, Constants.SunIlluminance, Constants.NightSkyLuminance);
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(float4(radiance, 1.0)));
}
