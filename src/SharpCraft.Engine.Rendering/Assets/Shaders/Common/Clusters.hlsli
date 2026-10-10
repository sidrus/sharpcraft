#pragma once

#include "Shared/PointLight.hlsli"

static const uint ClusterTilesX = 16;
static const uint ClusterTilesY = 9;
static const uint ClusterSlices = 24;
static const uint ClusterCount = ClusterTilesX * ClusterTilesY * ClusterSlices;
static const float ClusterNearDepth = 0.1;
static const float ClusterFarDepth = 400.0;
static const uint ClusterMaxLights = 256;
static const uint ClusterMaxLightsPerCluster = 100;
static const uint PointLightStride = 44;

uint ClusterSlice(float viewZ)
{
    float depth = max(-viewZ, ClusterNearDepth);
    float slice = floor(log(depth / ClusterNearDepth) / log(ClusterFarDepth / ClusterNearDepth) * ClusterSlices);
    return (uint)clamp(slice, 0.0, ClusterSlices - 1.0);
}

uint ClusterIndex(float2 pixel, float viewZ, float2 screenSize)
{
    float2 tile = floor(pixel / (screenSize / float2(ClusterTilesX, ClusterTilesY)));
    uint2 clamped = (uint2)clamp(tile, 0.0, float2(ClusterTilesX - 1.0, ClusterTilesY - 1.0));
    return clamped.x + clamped.y * ClusterTilesX + ClusterSlice(viewZ) * ClusterTilesX * ClusterTilesY;
}

float3 ClusterTileRay(uint x, uint y, float2 tanHalfFov)
{
    float2 ndc = float2(2.0 * x / ClusterTilesX - 1.0, 1.0 - 2.0 * y / ClusterTilesY);
    return float3(ndc * tanHalfFov, -1.0);
}

float ClusterSliceStartDepth(uint slice)
{
    return ClusterNearDepth * pow(ClusterFarDepth / ClusterNearDepth, (float)slice / ClusterSlices);
}

void ClusterBounds(uint index, float2 tanHalfFov, out float3 minimum, out float3 maximum)
{
    uint x = index % ClusterTilesX;
    uint y = index / ClusterTilesX % ClusterTilesY;
    uint slice = index / (ClusterTilesX * ClusterTilesY);
    float3 topLeft = ClusterTileRay(x, y, tanHalfFov);
    float3 bottomRight = ClusterTileRay(x + 1, y + 1, tanHalfFov);
    float nearDepth = ClusterSliceStartDepth(slice);
    float farDepth = ClusterSliceStartDepth(slice + 1);
    minimum = min(min(topLeft * nearDepth, topLeft * farDepth), min(bottomRight * nearDepth, bottomRight * farDepth));
    maximum = max(max(topLeft * nearDepth, topLeft * farDepth), max(bottomRight * nearDepth, bottomRight * farDepth));
}

bool SphereIntersectsAabb(float3 center, float radius, float3 minimum, float3 maximum)
{
    float3 offset = clamp(center, minimum, maximum) - center;
    return dot(offset, offset) <= radius * radius;
}

PointLight LoadPointLight(uint lightsIndex, uint byteOffset, uint lightIndex)
{
    ByteAddressBuffer lights = ResourceDescriptorHeap[lightsIndex];
    return lights.Load<PointLight>(byteOffset + lightIndex * PointLightStride);
}

float3 PointLightRadiance(PointLight light, float3 worldPosition, out float3 toLight)
{
    float3 offset = light.Position - worldPosition;
    float distance = length(offset);
    toLight = offset / max(distance, 1e-6);
    if (distance > light.Range)
    {
        return 0.0;
    }

    float attenuation = light.Attenuation.x + light.Attenuation.y * distance + light.Attenuation.z * distance * distance;
    return light.Color * light.Intensity / attenuation;
}
