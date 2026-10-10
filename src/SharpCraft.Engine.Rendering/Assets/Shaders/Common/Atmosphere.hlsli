#pragma once

#include "Common/Bindless.hlsli"
#include "Common/Math.hlsli"
#include "Common/Samplers.hlsli"
#include "Shared/AtmosphereConstants.hlsli"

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

static const float VIEWER_ALTITUDE = 1.0;
static const float VIEWER_RADIUS = PLANET_RADIUS + VIEWER_ALTITUDE;
static const float UNBOUNDED_DISTANCE = 1.0e9;

static const float TRANSMITTANCE_LUT_WIDTH = 256.0;
static const float TRANSMITTANCE_LUT_HEIGHT = 64.0;
static const float MULTIPLE_SCATTERING_LUT_SIZE = 32.0;
static const float SKY_VIEW_LUT_WIDTH = 192.0;

static const float3 BETA_AEROSOL = float3(4.996e-5, 4.996e-5, 4.996e-5);

static const float ATMOSPHERE_HORIZON_DISTANCE = sqrt((ATMOSPHERE_RADIUS - PLANET_RADIUS) * (ATMOSPHERE_RADIUS + PLANET_RADIUS));
static const float ISOTROPIC_PHASE = 1.0 / (4.0 * PI);

struct AtmosphereMedium
{
    float3 RayleighScattering;
    float3 MieScattering;
    float3 Extinction;
};

struct ScatteredLuminance
{
    float3 Luminance;
    float3 Transmittance;
};

struct ScatteringTransfer
{
    float3 Luminance;
    float3 Transfer;
};

AtmosphereMedium SampleAtmosphereMedium(float altitude, AtmosphereConstants constants)
{
    float clampedAltitude = max(altitude, 0.0);
    float mieDensity = DensityMie(clampedAltitude) * constants.MieScale;

    AtmosphereMedium medium;
    medium.RayleighScattering = BETA_RAYLEIGH * DensityRayleigh(clampedAltitude) * constants.RayleighScale;
    medium.MieScattering = BETA_AEROSOL * mieDensity;
    medium.Extinction = medium.RayleighScattering
        + BETA_AEROSOL * MIE_ABSORPTION_RATIO * mieDensity
        + BETA_OZONE * DensityOzone(clampedAltitude) * constants.OzoneScale;
    return medium;
}

float DistanceToAtmosphereTop(float radius, float cosZenith)
{
    float radialCos = radius * cosZenith;
    float discriminant = (ATMOSPHERE_RADIUS - radius) * (ATMOSPHERE_RADIUS + radius) + radialCos * radialCos;
    return max(0.0, -radialCos + sqrt(max(discriminant, 0.0)));
}

float GroundDiscriminant(float radius, float cosZenith)
{
    float radialCos = radius * cosZenith;
    return radialCos * radialCos - (radius - PLANET_RADIUS) * (radius + PLANET_RADIUS);
}

bool RayHitsGround(float radius, float cosZenith)
{
    return cosZenith < 0.0 && GroundDiscriminant(radius, cosZenith) >= 0.0;
}

float DistanceToGround(float radius, float cosZenith)
{
    return max(0.0, -radius * cosZenith - sqrt(max(GroundDiscriminant(radius, cosZenith), 0.0)));
}

float2 RadiusAndAltitudeAlongRay(float radius, float cosZenith, float distance)
{
    float aboveGround = distance * distance + 2.0 * radius * cosZenith * distance + (radius - PLANET_RADIUS) * (radius + PLANET_RADIUS);
    float sampleRadius = sqrt(max(aboveGround + PLANET_RADIUS * PLANET_RADIUS, 0.0));
    return float2(sampleRadius, aboveGround / (sampleRadius + PLANET_RADIUS));
}

float UnitToTexelCenter(float unit, float size)
{
    return 0.5 / size + unit * (1.0 - 1.0 / size);
}

float TexelCenterToUnit(float uv, float size)
{
    return (uv - 0.5 / size) / (1.0 - 1.0 / size);
}

float2 TransmittanceLutUv(float radius, float cosZenith)
{
    float rho = sqrt(max((radius - PLANET_RADIUS) * (radius + PLANET_RADIUS), 0.0));
    float minDistance = ATMOSPHERE_RADIUS - radius;
    float maxDistance = rho + ATMOSPHERE_HORIZON_DISTANCE;
    float distanceUnit = (DistanceToAtmosphereTop(radius, cosZenith) - minDistance) / (maxDistance - minDistance);
    return float2(
        UnitToTexelCenter(saturate(distanceUnit), TRANSMITTANCE_LUT_WIDTH),
        UnitToTexelCenter(saturate(rho / ATMOSPHERE_HORIZON_DISTANCE), TRANSMITTANCE_LUT_HEIGHT));
}

float2 TransmittanceLutParameters(float2 uv)
{
    float distanceUnit = TexelCenterToUnit(uv.x, TRANSMITTANCE_LUT_WIDTH);
    float rho = ATMOSPHERE_HORIZON_DISTANCE * TexelCenterToUnit(uv.y, TRANSMITTANCE_LUT_HEIGHT);
    float radius = sqrt(rho * rho + PLANET_RADIUS * PLANET_RADIUS);
    float minDistance = ATMOSPHERE_RADIUS - radius;
    float maxDistance = rho + ATMOSPHERE_HORIZON_DISTANCE;
    float distance = minDistance + distanceUnit * (maxDistance - minDistance);
    float cosZenith = distance <= 0.0
        ? 1.0
        : (ATMOSPHERE_HORIZON_DISTANCE * ATMOSPHERE_HORIZON_DISTANCE - rho * rho - distance * distance) / (2.0 * radius * distance);
    return float2(radius, clamp(cosZenith, -1.0, 1.0));
}

float2 MarchSegment(int index, int sampleCount, float rayLength)
{
    float start = float(index) / float(sampleCount);
    float end = float(index + 1) / float(sampleCount);
    float segmentStart = rayLength * start * start;
    float stepLength = rayLength * end * end - segmentStart;
    return float2(segmentStart + 0.5 * stepLength, stepLength);
}

float3 IntegrateTransmittance(float radius, float cosZenith, int sampleCount, AtmosphereConstants constants)
{
    float rayLength = DistanceToAtmosphereTop(radius, cosZenith);
    float3 opticalDepth = float3(0.0, 0.0, 0.0);

    [loop]
    for (int i = 0; i < sampleCount; i++)
    {
        float2 segment = MarchSegment(i, sampleCount, rayLength);
        float altitude = RadiusAndAltitudeAlongRay(radius, cosZenith, segment.x).y;
        opticalDepth += SampleAtmosphereMedium(altitude, constants).Extinction * segment.y;
    }

    return exp(-opticalDepth);
}

float3 SampleTransmittanceLut(uint index, float radius, float cosZenith)
{
    if (RayHitsGround(radius, cosZenith))
    {
        return float3(0.0, 0.0, 0.0);
    }

    Texture2D<float4> lut = ResourceDescriptorHeap[index];
    SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
    return lut.SampleLevel(linearClamp, TransmittanceLutUv(radius, cosZenith), 0).rgb;
}

float2 MultipleScatteringLutUv(float radius, float sunCosZenith)
{
    return float2(
        UnitToTexelCenter(saturate(sunCosZenith * 0.5 + 0.5), MULTIPLE_SCATTERING_LUT_SIZE),
        UnitToTexelCenter(saturate((radius - PLANET_RADIUS) / ATMOSPHERE_HEIGHT), MULTIPLE_SCATTERING_LUT_SIZE));
}

float2 MultipleScatteringLutParameters(float2 uv)
{
    float sunCosZenith = TexelCenterToUnit(uv.x, MULTIPLE_SCATTERING_LUT_SIZE) * 2.0 - 1.0;
    float radius = PLANET_RADIUS + TexelCenterToUnit(uv.y, MULTIPLE_SCATTERING_LUT_SIZE) * ATMOSPHERE_HEIGHT;
    return float2(radius, sunCosZenith);
}

float3 SampleMultipleScatteringLut(uint index, float radius, float sunCosZenith)
{
    Texture2D<float4> lut = ResourceDescriptorHeap[index];
    SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
    return lut.SampleLevel(linearClamp, MultipleScatteringLutUv(radius, sunCosZenith), 0).rgb;
}

float3 IntegrateSegment(float3 extinction, float stepLength)
{
    float3 opticalDepth = extinction * stepLength;
    float3 safeDepth = max(opticalDepth, 1e-4);
    float3 exact = (1.0 - exp(-safeDepth)) / safeDepth;
    float3 series = 1.0 - 0.5 * opticalDepth;
    return stepLength * lerp(series, exact, step(1e-4, opticalDepth));
}

ScatteringTransfer MarchScattering(float3 origin, float3 direction, float3 toSun, float maxDistance, int sampleCount, AtmosphereConstants constants, bool isotropic, out float3 transmittance)
{
    float radius = length(origin);
    float3 up = origin / radius;
    float cosZenith = dot(direction, up);
    float sunCosZenith = dot(toSun, up);
    float cosSunAngle = dot(direction, toSun);
    float rayLength = RayHitsGround(radius, cosZenith) ? DistanceToGround(radius, cosZenith) : DistanceToAtmosphereTop(radius, cosZenith);
    rayLength = min(rayLength, maxDistance);

    float phaseRayleigh = isotropic ? ISOTROPIC_PHASE : PhaseRayleigh(cosSunAngle);
    float phaseMie = isotropic ? ISOTROPIC_PHASE : PhaseMie(cosSunAngle, constants.MieG);

    ScatteringTransfer result;
    result.Luminance = float3(0.0, 0.0, 0.0);
    result.Transfer = float3(0.0, 0.0, 0.0);
    transmittance = float3(1.0, 1.0, 1.0);

    [loop]
    for (int i = 0; i < sampleCount; i++)
    {
        float2 segment = MarchSegment(i, sampleCount, rayLength);
        float distance = segment.x;
        float stepLength = segment.y;

        float2 samplePoint = RadiusAndAltitudeAlongRay(radius, cosZenith, distance);
        float sampleSunCosZenith = (radius * sunCosZenith + distance * cosSunAngle) / samplePoint.x;
        AtmosphereMedium medium = SampleAtmosphereMedium(samplePoint.y, constants);
        float3 scattering = medium.RayleighScattering + medium.MieScattering;

        float3 sunTransmittance = SampleTransmittanceLut(constants.TransmittanceIndex, samplePoint.x, sampleSunCosZenith);
        float3 source = sunTransmittance * (medium.RayleighScattering * phaseRayleigh + medium.MieScattering * phaseMie);
        if (!isotropic)
        {
            source += SampleMultipleScatteringLut(constants.MultipleScatteringIndex, samplePoint.x, sampleSunCosZenith) * scattering;
        }

        float3 weight = transmittance * IntegrateSegment(medium.Extinction, stepLength);
        result.Luminance += source * weight;
        result.Transfer += scattering * weight;
        transmittance *= exp(-medium.Extinction * stepLength);
    }

    return result;
}

ScatteredLuminance IntegrateScatteredLuminance(float3 origin, float3 direction, float3 toSun, float maxDistance, int sampleCount, AtmosphereConstants constants)
{
    ScatteredLuminance result;
    result.Luminance = MarchScattering(origin, direction, toSun, maxDistance, sampleCount, constants, false, result.Transmittance).Luminance;
    return result;
}

ScatteringTransfer IntegrateIsotropicScattering(float3 origin, float3 direction, float3 toSun, int sampleCount, AtmosphereConstants constants)
{
    float3 transmittance;
    return MarchScattering(origin, direction, toSun, UNBOUNDED_DISTANCE, sampleCount, constants, true, transmittance);
}

float SkyViewHorizonZenithAngle()
{
    float rho = sqrt((VIEWER_RADIUS - PLANET_RADIUS) * (VIEWER_RADIUS + PLANET_RADIUS));
    return PI - acos(rho / VIEWER_RADIUS);
}

float2 SkyViewLutUv(float3 direction, float3 toSun)
{
    float fromHorizon = SkyViewHorizonZenithAngle() - acos(clamp(direction.y, -1.0, 1.0));
    float v = 0.5 - 0.5 * sign(fromHorizon) * sqrt(abs(fromHorizon) / (0.5 * PI));

    float horizontalLengths = length(direction.xz) * length(toSun.xz);
    float cosAzimuth = horizontalLengths > 1e-6 ? dot(direction.xz, toSun.xz) / horizontalLengths : 1.0;
    float azimuth = acos(clamp(cosAzimuth, -1.0, 1.0));
    return float2(UnitToTexelCenter(azimuth / PI, SKY_VIEW_LUT_WIDTH), v);
}

float3 SkyViewLutDirection(float2 uv)
{
    float azimuth = TexelCenterToUnit(uv.x, SKY_VIEW_LUT_WIDTH) * PI;
    float aboveHorizon = 0.5 - uv.y;
    float zenithAngle = clamp(SkyViewHorizonZenithAngle() - 2.0 * PI * aboveHorizon * abs(aboveHorizon), 0.0, PI);
    return float3(sin(zenithAngle) * cos(azimuth), cos(zenithAngle), sin(zenithAngle) * sin(azimuth));
}

float3 SampleSkyViewLut(uint index, float3 direction, float3 toSun)
{
    Texture2D<float4> lut = ResourceDescriptorHeap[index];
    SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
    return lut.SampleLevel(linearClamp, SkyViewLutUv(direction, toSun), 0).rgb;
}
