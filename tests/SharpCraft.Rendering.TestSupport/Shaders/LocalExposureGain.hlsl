#include "Common/Bindless.hlsli"
#include "Common/LocalExposure.hlsli"

struct LocalExposureGainConstants
{
    float RegionLog;
    float FrameLog;
    float PixelLog;
    float Strength;
    uint OutputIndex;
};

PASS_CONSTANTS(LocalExposureGainConstants, Constants);

[numthreads(1, 1, 1)]
void CSMain()
{
    float gain = CalculateLocalExposureGain(Constants.RegionLog, Constants.FrameLog, Constants.PixelLog, Constants.Strength);
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(float4(gain, 0.0, 0.0, 0.0)));
}
