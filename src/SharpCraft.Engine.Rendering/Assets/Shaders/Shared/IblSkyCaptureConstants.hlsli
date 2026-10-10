#pragma once

struct IblSkyCaptureConstants
{
    float3 ToSun;
    uint OutputIndex;
    uint SkyViewIndex;
    float NightSkyLuminance;
    uint Size;
};
