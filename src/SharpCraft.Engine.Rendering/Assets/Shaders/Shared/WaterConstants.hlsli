#pragma once

struct WaterConstants
{
    float3 ChunkOrigin;
    uint VertexBufferIndex;
    uint SceneColorIndex;
    uint SceneDepthIndex;
    float NormalStrength;
    uint Flags;
    uint AerialPerspectiveIndex;
    uint HiZIndex;
    uint HiZMipCount;
};
