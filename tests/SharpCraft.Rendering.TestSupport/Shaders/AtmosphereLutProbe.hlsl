#include "Common/Bindless.hlsli"
#include "Common/Atmosphere.hlsli"
#include "Common/Ibl.hlsli"

struct AtmosphereLutProbeConstants
{
    float3 Direction;
    uint OutputIndex;
    float Radius;
    float CosZenith;
    uint SkyViewIndex;
    uint OutputOffset;
    float NightSkyLuminance;
};

PASS_CONSTANTS(AtmosphereLutProbeConstants, Constants);
CONSTANT_BUFFER(AtmosphereConstants, g_Atmosphere);

static const int IntegrationSampleCount = 32;
static const uint IlluminanceSampleCount = 4096;

void StoreResult(float3 value)
{
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(Constants.OutputOffset, asuint(float4(value, 1.0)));
}

[numthreads(1, 1, 1)]
void CSTransmittance()
{
    StoreResult(SampleTransmittanceLut(g_Atmosphere.TransmittanceIndex, Constants.Radius, Constants.CosZenith));
}

[numthreads(1, 1, 1)]
void CSSkyView()
{
    StoreResult(SampleSkyViewLut(Constants.SkyViewIndex, normalize(Constants.Direction), g_Atmosphere.ToSun));
}

[numthreads(1, 1, 1)]
void CSIntegration()
{
    ScatteredLuminance scattered = IntegrateScatteredLuminance(
        float3(0.0, VIEWER_RADIUS, 0.0),
        normalize(Constants.Direction),
        g_Atmosphere.ToSun,
        UNBOUNDED_DISTANCE,
        IntegrationSampleCount,
        g_Atmosphere);
    StoreResult(scattered.Luminance * g_Atmosphere.SunIlluminance);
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
        illuminance += SampleSkyViewLut(Constants.SkyViewIndex, direction, g_Atmosphere.ToSun);
    }

    StoreResult(PI * illuminance / float(IlluminanceSampleCount));
}

[numthreads(1, 1, 1)]
void CSCapture()
{
    StoreResult(CaptureSkyRadiance(Constants.Direction, Constants.SkyViewIndex, g_Atmosphere.ToSun, Constants.NightSkyLuminance));
}
