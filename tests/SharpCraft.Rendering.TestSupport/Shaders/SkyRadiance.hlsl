#include "Common/Bindless.hlsli"
#include "Common/Atmosphere.hlsli"

struct SkyProbeConstants
{
    float3 SunDirection;
    uint OutputIndex;
    float3 SunIlluminance;
    float MieG;
    float3 ViewDirection;
};

PASS_CONSTANTS(SkyProbeConstants, Constants);

static const uint IlluminanceSampleCount = 4096;
static const int IlluminanceViewSamples = 8;
static const int RadianceViewSamples = 16;

float RadicalInverseVdc(uint bits)
{
    return float(reversebits(bits)) * 2.3283064365386963e-10;
}

float2 Hammersley(uint i, uint n)
{
    return float2(float(i) / float(n), RadicalInverseVdc(i));
}

void StoreResult(float3 value)
{
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(float4(value, 1.0)));
}

[numthreads(1, 1, 1)]
void CSRadiance()
{
    StoreResult(SkyRadiance(normalize(Constants.ViewDirection), Constants.SunDirection, Constants.SunIlluminance, Constants.MieG, RadianceViewSamples));
}

[numthreads(1, 1, 1)]
void CSIlluminance()
{
    float3 illuminance = float3(0.0, 0.0, 0.0);

    [loop]
    for (uint i = 0; i < IlluminanceSampleCount; i++)
    {
        float2 xi = Hammersley(i, IlluminanceSampleCount);
        float cosTheta = sqrt(1.0 - xi.x);
        float sinTheta = sqrt(xi.x);
        float phi = TWO_PI * xi.y;

        float3 direction = float3(sinTheta * cos(phi), cosTheta, sinTheta * sin(phi));
        illuminance += SkyRadiance(direction, Constants.SunDirection, Constants.SunIlluminance, Constants.MieG, IlluminanceViewSamples);
    }

    StoreResult(PI * illuminance / float(IlluminanceSampleCount));
}
