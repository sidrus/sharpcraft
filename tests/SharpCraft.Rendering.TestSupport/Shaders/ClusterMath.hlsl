#include "Common/Bindless.hlsli"
#include "Common/Clusters.hlsli"

struct ClusterMathConstants
{
    float2 Pixel;
    float2 ScreenSize;
    float2 TanHalfFov;
    float ViewZ;
    uint Cluster;
    uint OutputIndex;
};

PASS_CONSTANTS(ClusterMathConstants, Constants);

[numthreads(1, 1, 1)]
void CSIndex()
{
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(float4(ClusterIndex(Constants.Pixel, Constants.ViewZ, Constants.ScreenSize), 0.0, 0.0, 0.0)));
}

[numthreads(1, 1, 1)]
void CSMinimum()
{
    float3 minimum;
    float3 maximum;
    ClusterBounds(Constants.Cluster, Constants.TanHalfFov, minimum, maximum);
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(float4(minimum, 0.0)));
}

[numthreads(1, 1, 1)]
void CSMaximum()
{
    float3 minimum;
    float3 maximum;
    ClusterBounds(Constants.Cluster, Constants.TanHalfFov, minimum, maximum);
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(float4(maximum, 0.0)));
}
