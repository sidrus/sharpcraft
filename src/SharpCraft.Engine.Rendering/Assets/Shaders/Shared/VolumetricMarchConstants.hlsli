#pragma once

struct VolumetricMarchConstants
{
    uint DepthIndex;
    uint Steps;
    float FrameJitter;
    float Density;
    float Extinction;
    float Intensity;
    float MieG;
    float MaxDistance;
    float3 FogColor;
};
