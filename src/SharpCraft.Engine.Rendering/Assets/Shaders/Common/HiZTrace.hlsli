#pragma once

static const float HiZCrossingTexels = 1e-3;
static const float HiZNever = 1e30;

struct HiZHit
{
    float2 Uv;
    float Depth;
    uint Found;
};

uint2 HiZLevelSize(uint2 baseSize, uint level)
{
    return max(baseSize >> level, uint2(1u, 1u));
}

uint2 HiZCell(float2 texel, uint2 baseSize, uint level)
{
    return min(uint2(texel) >> level, HiZLevelSize(baseSize, level) - 1u);
}

float HiZCellExit(float3 origin, float3 direction, uint2 cell, uint2 baseSize, uint level)
{
    uint2 lastCell = HiZLevelSize(baseSize, level) - 1u;
    float2 low = float2(cell << level);
    float2 high = float2(select(cell == lastCell, baseSize, (cell + 1u) << level));
    float2 boundary = select(direction.xy > 0.0, high, low);
    float2 exits = select(direction.xy != 0.0, (boundary - origin.xy) / direction.xy, float2(HiZNever, HiZNever));
    return min(exits.x, exits.y);
}

HiZHit TraceHiZ(Texture2D<float> hiZ, uint mipCount, float2 baseSize, float3 start, float3 end, float near, float thickness, uint maxIterations)
{
    HiZHit result = { float2(0.0, 0.0), 0.0, 0u };
    uint2 size = uint2(baseSize);
    float3 origin = float3(start.xy * baseSize, start.z);
    float3 direction = float3((end.xy - start.xy) * baseSize, end.z - start.z);
    float crossing = HiZCrossingTexels / max(max(abs(direction.x), abs(direction.y)), 1e-6);
    uint level = 0u;
    float t = HiZCellExit(origin, direction, HiZCell(origin.xy, size, 0u), size, 0u) + crossing;

    for (uint iteration = 0u; iteration < maxIterations; iteration++)
    {
        float3 position = origin + direction * t;
        if (t > 1.0 || any(position.xy < 0.0) || any(position.xy >= baseSize))
        {
            return result;
        }

        uint2 cell = HiZCell(position.xy, size, level);
        float nearest = hiZ.Load(int3(cell, level));
        float exit = HiZCellExit(origin, direction, cell, size, level);
        float reach = direction.z < 0.0 ? (nearest - origin.z) / direction.z : HiZNever;
        bool inFront = position.z > nearest;
        if (inFront && reach >= exit)
        {
            t = exit + crossing;
            level = min(level + 1u, mipCount - 1u);
            continue;
        }

        float surfaceT = inFront ? reach : t;
        if (level > 0u)
        {
            t = surfaceT;
            level--;
            continue;
        }

        float rayDepth = inFront ? nearest : position.z;
        if (surfaceT <= 1.0 && nearest > 0.0 && rayDepth > 0.0 && near / rayDepth - near / nearest <= thickness)
        {
            result.Uv = (origin.xy + direction.xy * surfaceT) / baseSize;
            result.Depth = nearest;
            result.Found = 1u;
            return result;
        }

        t = exit + crossing;
    }

    return result;
}
