#include "Common/Bindless.hlsli"
#include "Common/Clusters.hlsli"

struct PointLightFalloffConstants
{
    float Distance;
    float Range;
    uint OutputIndex;
};

PASS_CONSTANTS(PointLightFalloffConstants, Constants);

[numthreads(1, 1, 1)]
void CSMain()
{
    PointLight light;
    light.Position = 0.0;
    light.Range = Constants.Range;
    light.Color = 1.0;
    light.Intensity = 1.0;
    float3 toLight;
    float3 radiance = PointLightRadiance(light, float3(Constants.Distance, 0.0, 0.0), toLight);
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(float4(radiance, 0.0)));
}
