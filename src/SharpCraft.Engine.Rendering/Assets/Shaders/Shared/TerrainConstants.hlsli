#pragma once

struct TerrainConstants
{
    float3 ChunkOrigin;
    uint VertexBufferIndex;
    uint AlbedoIndex;
    uint NormalIndex;
    uint AmbientOcclusionIndex;
    uint MetallicIndex;
    uint RoughnessIndex;
    uint MaterialFlags;
    float NormalStrength;
    float AmbientOcclusionStrength;
    float MetallicStrength;
    float RoughnessStrength;
    uint ScreenOcclusionIndex;
};
