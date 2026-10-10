#pragma once

struct ExposureAverageConstants
{
    uint HistogramIndex;
    uint ExposureIndex;
    float MinLogLuminance;
    float LogLuminanceRange;
    float TimeCoefficient;
    float InversePreExposure;
    float MinEv100;
    float MaxEv100;
    float LowPercentile;
    float HighPercentile;
};
