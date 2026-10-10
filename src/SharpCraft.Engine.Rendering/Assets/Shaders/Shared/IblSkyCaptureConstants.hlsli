#pragma once

struct IblSkyCaptureConstants
{
    float3 ToSun;
    uint OutputIndex;
    float3 SunColor;
    float MieG;
    float SunIlluminance;
    float NightSkyLuminance;
    uint Size;
};
