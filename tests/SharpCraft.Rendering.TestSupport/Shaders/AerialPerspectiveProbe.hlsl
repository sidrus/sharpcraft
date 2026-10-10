#include "Common/Bindless.hlsli"
#include "Common/AerialPerspective.hlsli"
#include "Common/Atmosphere.hlsli"

struct AerialPerspectiveProbeConstants
{
    float3 Direction;
    uint OutputIndex;
    float2 Uv;
    float Distance;
    uint AtlasIndex;
    uint OutputOffset;
};

PASS_CONSTANTS(AerialPerspectiveProbeConstants, Constants);
CONSTANT_BUFFER(AtmosphereConstants, g_Atmosphere);

static const int IntegrationSampleCount = 32;

void StoreResult(float4 value)
{
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(Constants.OutputOffset, asuint(value));
}

[numthreads(1, 1, 1)]
void CSSample()
{
    StoreResult(SampleAerialPerspective(Constants.AtlasIndex, Constants.Uv, Constants.Distance));
}

[numthreads(1, 1, 1)]
void CSIntegration()
{
    ScatteredLuminance scattered = IntegrateScatteredLuminance(
        float3(0.0, VIEWER_RADIUS, 0.0),
        normalize(Constants.Direction),
        g_Atmosphere.ToSun,
        Constants.Distance,
        IntegrationSampleCount,
        g_Atmosphere);
    StoreResult(float4(scattered.Luminance * g_Atmosphere.SunIlluminance, dot(scattered.Transmittance, 1.0 / 3.0)));
}
