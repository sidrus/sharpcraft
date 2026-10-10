#pragma once

#include "Common/Ibl.hlsli"
#include "Common/Math.hlsli"

static const uint OccupancyLevelSize = 64;
static const uint OccupancyWordsPerLevel = 8192;
static const uint OccupancyMaxStepsPerLevel = 192;
static const uint SkyVisibilityRayCount = 4;
static const float SkyVisibilitySurfaceOffset = 0.05;
static const float OccupancyLevelEntryNudge = 1e-3;
static const float OccupancyUnreachable = 1e30;

struct OccupancyClipmap
{
    uint BufferIndex;
    uint LevelCount;
    float4 Levels[3];
};

OccupancyClipmap CreateOccupancyClipmap(uint bufferIndex, uint levelCount, float4 level0, float4 level1, float4 level2)
{
    OccupancyClipmap clipmap;
    clipmap.BufferIndex = bufferIndex;
    clipmap.LevelCount = levelCount;
    clipmap.Levels[0] = level0;
    clipmap.Levels[1] = level1;
    clipmap.Levels[2] = level2;
    return clipmap;
}

float CalculateOccupancyCellSize(uint level)
{
    return float(1u << level);
}

uint FindOccupancyLevel(OccupancyClipmap clipmap, float3 position)
{
    for (uint level = 0; level < clipmap.LevelCount; level++)
    {
        float3 minimum = clipmap.Levels[level].xyz;
        float3 maximum = minimum + float(OccupancyLevelSize) * CalculateOccupancyCellSize(level);
        if (all(position >= minimum) && all(position < maximum))
        {
            return level;
        }
    }

    return clipmap.LevelCount;
}

bool IsOccupancyCellOccupied(OccupancyClipmap clipmap, uint level, int3 cell)
{
    ByteAddressBuffer occupancy = ResourceDescriptorHeap[clipmap.BufferIndex];
    uint bitIndex = (uint(cell.y) * OccupancyLevelSize + uint(cell.z)) * OccupancyLevelSize + uint(cell.x);
    uint word = occupancy.Load((level * OccupancyWordsPerLevel + (bitIndex >> 5)) * 4);
    return ((word >> (bitIndex & 31)) & 1) != 0;
}

uint SelectNearestAxis(float3 crossing)
{
    if (crossing.x <= crossing.y && crossing.x <= crossing.z)
    {
        return 0;
    }

    return crossing.y <= crossing.z ? 1 : 2;
}

float TraceOccupancy(OccupancyClipmap clipmap, float3 origin, float3 direction)
{
    uint startLevel = FindOccupancyLevel(clipmap, origin);
    if (startLevel >= clipmap.LevelCount)
    {
        return -1.0;
    }

    uint lastLevel = clipmap.LevelCount - 1;
    float top = clipmap.Levels[lastLevel].w;
    bool3 moving = direction != 0.0;
    float3 safeDirection = select(moving, direction, 1.0);
    int3 stepDirection = int3(sign(direction));
    float3 boundaryOffset = select(direction > 0.0, 1.0, 0.0);
    float distance = 0.0;

    for (uint level = startLevel; level <= lastLevel; level++)
    {
        float cellSize = CalculateOccupancyCellSize(level);
        float3 minimum = clipmap.Levels[level].xyz;
        float nudge = level == startLevel ? 0.0 : OccupancyLevelEntryNudge * cellSize;
        float3 entry = origin + direction * (distance + nudge);
        int3 cell = clamp(int3(floor((entry - minimum) / cellSize)), 0, int(OccupancyLevelSize) - 1);
        bool exited = false;

        for (uint stepIndex = 0; stepIndex < OccupancyMaxStepsPerLevel && !exited; stepIndex++)
        {
            if (direction.y >= 0.0 && origin.y + direction.y * distance >= top)
            {
                return -1.0;
            }

            if (IsOccupancyCellOccupied(clipmap, level, cell))
            {
                return distance;
            }

            float3 boundary = minimum + (float3(cell) + boundaryOffset) * cellSize;
            float3 crossing = select(moving, (boundary - origin) / safeDirection, OccupancyUnreachable);
            uint axis = SelectNearestAxis(crossing);
            distance = crossing[axis];
            cell[axis] += stepDirection[axis];
            exited = cell[axis] < 0 || cell[axis] >= int(OccupancyLevelSize);
        }

        if (!exited)
        {
            return -1.0;
        }

        if (level == lastLevel)
        {
            return cell.y < 0 ? distance : -1.0;
        }
    }

    return -1.0;
}

float CalculateInterleavedGradientNoise(float2 position)
{
    return frac(52.9829189 * frac(dot(position, float2(0.06711056, 0.00583715))));
}

void CreateOrthonormalBasis(float3 normal, out float3 tangent, out float3 bitangent)
{
    float signZ = normal.z >= 0.0 ? 1.0 : -1.0;
    float a = -1.0 / (signZ + normal.z);
    float b = normal.x * normal.y * a;
    tangent = float3(1.0 + signZ * normal.x * normal.x * a, signZ * b, -signZ * normal.x);
    bitangent = float3(b, signZ + normal.y * normal.y * a, -normal.y);
}

float3 CalculateSkyVisibilityOrigin(OccupancyClipmap clipmap, float3 worldPosition, float3 normal)
{
    float3 origin = worldPosition + normal * SkyVisibilitySurfaceOffset;
    uint offsetLevel = 0;
    uint level = FindOccupancyLevel(clipmap, origin);
    while (level > offsetLevel && level < clipmap.LevelCount)
    {
        offsetLevel = level;
        origin = worldPosition + normal * (CalculateOccupancyCellSize(level) + SkyVisibilitySurfaceOffset);
        level = FindOccupancyLevel(clipmap, origin);
    }

    return origin;
}

float EvaluateSkyVisibility(OccupancyClipmap clipmap, float3 worldPosition, float3 normal, uint2 pixel, uint frameIndex)
{
    if (clipmap.LevelCount == 0)
    {
        return 1.0;
    }

    float frameOffset = 5.588238 * float(frameIndex & 63);
    float2 rotation = float2(
        CalculateInterleavedGradientNoise(float2(pixel) + frameOffset),
        CalculateInterleavedGradientNoise(float2(pixel) + float2(17.0, 59.0) + frameOffset));
    float3 tangent;
    float3 bitangent;
    CreateOrthonormalBasis(normal, tangent, bitangent);
    float3 origin = CalculateSkyVisibilityOrigin(clipmap, worldPosition, normal);
    uint escaped = 0;

    for (uint i = 0; i < SkyVisibilityRayCount; i++)
    {
        float2 xi = frac(Hammersley(i, SkyVisibilityRayCount) + rotation);
        float radius = sqrt(xi.x);
        float azimuth = TWO_PI * xi.y;
        float3 direction = tangent * (radius * cos(azimuth)) + bitangent * (radius * sin(azimuth)) + normal * sqrt(1.0 - xi.x);
        if (TraceOccupancy(clipmap, origin, direction) < 0.0)
        {
            escaped++;
        }
    }

    return float(escaped) / float(SkyVisibilityRayCount);
}
