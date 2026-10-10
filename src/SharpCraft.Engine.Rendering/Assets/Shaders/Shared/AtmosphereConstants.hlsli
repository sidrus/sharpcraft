#pragma once

struct AtmosphereConstants
{
    float3 ToSun;
    float MieG;
    float3 SunIlluminance;
    float RayleighScale;
    float MieScale;
    float OzoneScale;
    uint TransmittanceIndex;
    uint MultipleScatteringIndex;
};
