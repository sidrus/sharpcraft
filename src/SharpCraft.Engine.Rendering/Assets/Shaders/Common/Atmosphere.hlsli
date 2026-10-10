#pragma once

#include "Common/Math.hlsli"

static const float PLANET_RADIUS = 6371000.0;
static const float ATMOSPHERE_HEIGHT = 100000.0;
static const float ATMOSPHERE_RADIUS = PLANET_RADIUS + ATMOSPHERE_HEIGHT;

static const float H_RAYLEIGH = 8500.0;
static const float H_MIE = 1200.0;

static const float3 BETA_RAYLEIGH = float3(5.802e-6, 13.558e-6, 33.1e-6);
static const float3 BETA_MIE = float3(3.996e-6, 3.996e-6, 3.996e-6);
static const float3 BETA_OZONE = float3(0.650e-6, 1.881e-6, 0.085e-6);

static const float MIE_ABSORPTION_RATIO = 1.11;
static const float MS_STRENGTH = 0.12;

static const int SUN_TRANSMITTANCE_STEPS = 6;

float DensityRayleigh(float altitude)
{
    return exp(-altitude / H_RAYLEIGH);
}

float DensityMie(float altitude)
{
    return exp(-altitude / H_MIE);
}

float DensityOzone(float altitude)
{
    float ozonePeak = 25000.0;
    float ozoneWidth = 15000.0;
    return max(0.0, 1.0 - abs(altitude - ozonePeak) / ozoneWidth);
}

float PhaseRayleigh(float cosTheta)
{
    return (3.0 / (16.0 * PI)) * (1.0 + cosTheta * cosTheta);
}

float PhaseMie(float cosTheta, float g)
{
    float g2 = g * g;
    float denom = 1.0 + g2 - 2.0 * g * cosTheta;
    return (1.0 / (4.0 * PI)) * ((1.0 - g2) / (denom * sqrt(max(denom, 1e-6))));
}

float2 RaySphereIntersect(float3 origin, float3 dir, float radius)
{
    float a = dot(dir, dir);
    float b = 2.0 * dot(dir, origin);
    float c = dot(origin, origin) - radius * radius;
    float d = b * b - 4.0 * a * c;

    if (d < 0.0)
    {
        return float2(-1.0, -1.0);
    }

    d = sqrt(d);
    return float2(-b - d, -b + d) / (2.0 * a);
}

float3 ComputeTransmittance(float3 opticalDepth)
{
    return exp(-(
        BETA_RAYLEIGH * opticalDepth.x +
        BETA_MIE * MIE_ABSORPTION_RATIO * opticalDepth.y +
        BETA_OZONE * opticalDepth.z));
}

float3 TransmittanceToSun(float altitude, float cosZenith)
{
    altitude = max(altitude, 0.0);

    float3 pos = float3(0.0, PLANET_RADIUS + altitude, 0.0);
    float sinZenith = sqrt(max(1.0 - cosZenith * cosZenith, 0.0));
    float3 dir = float3(sinZenith, cosZenith, 0.0);

    float2 planetHit = RaySphereIntersect(pos, dir, PLANET_RADIUS);
    if (planetHit.y > 0.0)
    {
        return float3(0.0, 0.0, 0.0);
    }

    float2 atmosphereHit = RaySphereIntersect(pos, dir, ATMOSPHERE_RADIUS);
    float rayLength = max(atmosphereHit.y, 0.0);

    float stepSize = rayLength / float(SUN_TRANSMITTANCE_STEPS);
    float3 opticalDepth = float3(0.0, 0.0, 0.0);
    for (int i = 0; i < SUN_TRANSMITTANCE_STEPS; i++)
    {
        float3 samplePos = pos + dir * (float(i) + 0.5) * stepSize;
        float sampleAltitude = length(samplePos) - PLANET_RADIUS;
        opticalDepth += float3(DensityRayleigh(sampleAltitude), DensityMie(sampleAltitude), DensityOzone(sampleAltitude)) * stepSize;
    }

    return ComputeTransmittance(opticalDepth);
}

float3 ComputeSkyColor(float3 viewDir, float3 sunDir, float mieG, int numSamples)
{
    float3 rayOrigin = float3(0.0, PLANET_RADIUS + 1.0, 0.0);

    float2 atmosphereHit = RaySphereIntersect(rayOrigin, viewDir, ATMOSPHERE_RADIUS);
    if (atmosphereHit.y < 0.0)
    {
        return float3(0.0, 0.0, 0.0);
    }

    float2 planetHit = RaySphereIntersect(rayOrigin, viewDir, PLANET_RADIUS);
    float rayLength = planetHit.x > 0.0 ? planetHit.x : atmosphereHit.y;

    float stepSize = rayLength / float(numSamples);

    float3 scatteringR = float3(0.0, 0.0, 0.0);
    float3 scatteringM = float3(0.0, 0.0, 0.0);
    float3 opticalDepth = float3(0.0, 0.0, 0.0);

    float cosTheta = dot(viewDir, sunDir);
    float phaseR = PhaseRayleigh(cosTheta);
    float phaseM = PhaseMie(cosTheta, mieG);

    for (int i = 0; i < numSamples; i++)
    {
        float3 samplePos = rayOrigin + viewDir * (float(i) + 0.5) * stepSize;
        float altitude = length(samplePos) - PLANET_RADIUS;

        if (altitude < 0.0)
        {
            break;
        }

        float densityR = DensityRayleigh(altitude);
        float densityM = DensityMie(altitude);
        float densityO = DensityOzone(altitude);

        opticalDepth += float3(densityR, densityM, densityO) * stepSize;

        float3 viewTransmittance = ComputeTransmittance(opticalDepth);

        float sunCosZenith = dot(normalize(samplePos), sunDir);
        float3 sunTransmittance = TransmittanceToSun(altitude, sunCosZenith);

        float3 totalTransmittance = viewTransmittance * sunTransmittance;

        scatteringR += totalTransmittance * densityR * stepSize;
        scatteringM += totalTransmittance * densityM * stepSize;
    }

    return scatteringR * BETA_RAYLEIGH * (phaseR + MS_STRENGTH) + scatteringM * BETA_MIE * phaseM;
}

float3 SkyRadiance(float3 viewDir, float3 sunDirection, float3 sunIlluminance, float mieG, int samples)
{
    float3 sky = ComputeSkyColor(viewDir, sunDirection, mieG, samples);
    return max(sky, float3(0.0, 0.0, 0.0)) * sunIlluminance;
}

float3 NightSkyRadiance(float3 viewDir, float nightSkyLuminance)
{
    float3 nightZenith = nightSkyLuminance * float3(0.45, 0.70, 1.40);
    float3 nightHorizon = nightSkyLuminance * float3(1.00, 1.00, 1.10);
    return lerp(nightHorizon, nightZenith, saturate(viewDir.y));
}
