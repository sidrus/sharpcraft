#pragma once

struct ExposureHistogramConstants
{
    uint SceneIndex;
    uint HistogramIndex;
    float MinLogLuminance;
    float InverseLogLuminanceRange;
    uint Width;
    uint Height;
};
