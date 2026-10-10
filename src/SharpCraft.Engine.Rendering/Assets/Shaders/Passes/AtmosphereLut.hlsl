#include "Common/Bindless.hlsli"
#include "Common/Atmosphere.hlsli"
#include "Common/Fullscreen.hlsli"

PASS_CONSTANTS(AtmosphereConstants, g_Atmosphere);

static const int TransmittanceSteps = 40;
static const int MultipleScatteringSteps = 20;
static const int MultipleScatteringGridSize = 8;
static const int SkyViewSteps = 32;

float4 PSTransmittance(FullscreenVaryings input) : SV_Target
{
    float2 parameters = TransmittanceLutParameters(input.Uv);
    return float4(IntegrateTransmittance(parameters.x, parameters.y, TransmittanceSteps, g_Atmosphere), 1.0);
}

float4 PSMultipleScattering(FullscreenVaryings input) : SV_Target
{
    float2 parameters = MultipleScatteringLutParameters(input.Uv);
    float sunCosZenith = parameters.y;
    float3 origin = float3(0.0, parameters.x, 0.0);
    float3 toSun = float3(sqrt(saturate(1.0 - sunCosZenith * sunCosZenith)), sunCosZenith, 0.0);

    float3 secondOrder = float3(0.0, 0.0, 0.0);
    float3 transfer = float3(0.0, 0.0, 0.0);

    [loop]
    for (int i = 0; i < MultipleScatteringGridSize; i++)
    {
        float phi = TWO_PI * (float(i) + 0.5) / float(MultipleScatteringGridSize);

        [loop]
        for (int j = 0; j < MultipleScatteringGridSize; j++)
        {
            float cosTheta = 1.0 - 2.0 * (float(j) + 0.5) / float(MultipleScatteringGridSize);
            float sinTheta = sqrt(saturate(1.0 - cosTheta * cosTheta));
            float3 direction = float3(sinTheta * cos(phi), cosTheta, sinTheta * sin(phi));

            ScatteringTransfer scattering = IntegrateIsotropicScattering(origin, direction, toSun, MultipleScatteringSteps, g_Atmosphere);
            secondOrder += scattering.Luminance;
            transfer += scattering.Transfer;
        }
    }

    float directionCount = float(MultipleScatteringGridSize * MultipleScatteringGridSize);
    secondOrder /= directionCount;
    transfer /= directionCount;
    return float4(secondOrder / (1.0 - transfer), 1.0);
}

float4 PSSkyView(FullscreenVaryings input) : SV_Target
{
    float sunCosZenith = g_Atmosphere.ToSun.y;
    float3 toSun = float3(sqrt(saturate(1.0 - sunCosZenith * sunCosZenith)), sunCosZenith, 0.0);
    float3 direction = SkyViewLutDirection(input.Uv);

    ScatteredLuminance scattered = IntegrateScatteredLuminance(float3(0.0, VIEWER_RADIUS, 0.0), direction, toSun, UNBOUNDED_DISTANCE, SkyViewSteps, g_Atmosphere);
    return float4(scattered.Luminance * g_Atmosphere.SunIlluminance, 1.0);
}
