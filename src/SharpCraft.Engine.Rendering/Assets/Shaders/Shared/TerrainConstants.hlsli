#pragma once

struct TerrainConstants
{
    float3 ChunkOrigin;
    uint VertexBufferIndex;
    uint AlbedoIndex;
    uint NormalIndex;
    uint SpecularIndex;
    uint MaterialFlags;
    float NormalStrength;
    float AmbientOcclusionStrength;
    float ParallaxDepth;
    uint ScreenOcclusionIndex;
    uint ContactShadowIndex;
};
