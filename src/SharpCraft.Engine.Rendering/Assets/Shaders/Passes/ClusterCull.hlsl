#include "Common/Bindless.hlsli"
#include "Common/Clusters.hlsli"
#include "Shared/ClusterCullConstants.hlsli"

CONSTANT_BUFFER(ClusterCullConstants, g_Cull);

[numthreads(64, 1, 1)]
void CSMain(uint3 threadId : SV_DispatchThreadID)
{
    uint cluster = threadId.x;
    if (cluster >= ClusterCount)
    {
        return;
    }

    float3 minimum;
    float3 maximum;
    ClusterBounds(cluster, g_Cull.TanHalfFov, minimum, maximum);

    RWByteAddressBuffer indices = ResourceDescriptorHeap[g_Cull.IndicesIndex];
    uint slot = cluster * ClusterMaxLightsPerCluster;
    uint count = 0;
    for (uint light = 0; light < g_Cull.LightCount && count < ClusterMaxLightsPerCluster; light++)
    {
        PointLight pointLight = LoadPointLight(g_Cull.LightsIndex, g_Cull.LightsByteOffset, light);
        float3 center = mul(float4(pointLight.Position, 1.0), g_Cull.View).xyz;
        if (SphereIntersectsAabb(center, pointLight.Range, minimum, maximum))
        {
            indices.Store((slot + count) * 4, light);
            count++;
        }
    }

    RWByteAddressBuffer counts = ResourceDescriptorHeap[g_Cull.CountsIndex];
    counts.Store(cluster * 4, count);
}
