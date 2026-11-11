#include "Common/Bindless.hlsli"
#include "Common/AerialPerspective.hlsli"
#include "Common/Samplers.hlsli"
#include "Common/Screen.hlsli"
#include "Common/Brdf.hlsli"
#include "Common/Shadows.hlsli"
#include "Common/Clusters.hlsli"
#include "Common/SkyVisibility.hlsli"
#include "Common/WaterMedium.hlsli"
#include "Shared/FrameConstants.hlsli"
#include "Shared/WaterConstants.hlsli"

PASS_CONSTANTS(WaterConstants, g_Water);
CONSTANT_BUFFER(FrameConstants, g_Frame);

static const uint WaterVertexStride = 32;
static const uint NormalByteOffset = 20;
static const uint SsrFlag = 1;
static const uint AerialPerspectiveFlag = 2;
static const uint IblFlag = 1;

static const float WaterRoughness = 0.02;
static const float RefractionStrength = 0.03;
static const float RefractionFadeDistance = 2.0;

static const float2 WaveDirections[3] = { float2(0.9, 0.6), float2(-0.5, 1.1), float2(1.3, -0.35) };
static const float WaveAmplitudes[3] = { 0.06, 0.045, 0.03 };
static const float WaveSpeeds[3] = { 1.6, 1.2, 2.1 };

static const int SsrSteps = 48;
static const int SsrRefineSteps = 5;

struct WaterVaryings
{
    float4 Position : SV_Position;
    float3 WorldPosition : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float3 Tangent : TEXCOORD2;
    float3 Bitangent : TEXCOORD3;
};

struct WaterOutput
{
    float4 Color : SV_Target0;
    float Distance : SV_Target1;
};

WaterVaryings VSMain(uint vertexId : SV_VertexID)
{
    ByteAddressBuffer vertices = ResourceDescriptorHeap[g_Water.VertexBufferIndex];
    uint offset = vertexId * WaterVertexStride;

    float3 worldPosition = asfloat(vertices.Load3(offset)) + g_Water.ChunkOrigin;
    float3 normal = normalize(asfloat(vertices.Load3(offset + NormalByteOffset)));

    float time = g_Frame.Time;
    worldPosition.y += sin(worldPosition.x * 0.5 + time * 2.0) * 0.02
        + sin(worldPosition.z * 0.7 + time * 1.5) * 0.015
        + sin((worldPosition.x + worldPosition.z) * 0.3 + time * 2.5) * 0.01;

    float3 tangent = abs(normal.y) > 0.5 ? float3(1.0, 0.0, 0.0)
        : abs(normal.z) > 0.5 ? float3(1.0, 0.0, 0.0)
        : float3(0.0, 0.0, 1.0);
    tangent = normalize(tangent - dot(tangent, normal) * normal);

    WaterVaryings output;
    output.Position = mul(float4(worldPosition, 1.0), g_Frame.ViewProjection);
    output.WorldPosition = worldPosition;
    output.Normal = normal;
    output.Tangent = tangent;
    output.Bitangent = cross(normal, tangent);
    return output;
}

float GeometrySchlickGgxDirect(float nDotV, float roughness)
{
    float r = roughness + 1.0;
    float k = (r * r) / 8.0;
    return nDotV / max(nDotV * (1.0 - k) + k, 1e-7);
}

float GeometrySmithDirect(float3 n, float3 v, float3 l, float roughness)
{
    return GeometrySchlickGgxDirect(max(dot(n, v), 0.0), roughness) * GeometrySchlickGgxDirect(max(dot(n, l), 0.0), roughness);
}

float3 EvaluateHighlight(float3 n, float3 v, float3 l, float3 radiance)
{
    float nDotL = max(dot(n, l), 0.0);
    float nDotV = max(dot(n, v), 0.0);
    float3 h = normalize(v + l);
    float d = DistributionGgx(n, h, WaterRoughness);
    float g = GeometrySmithDirect(n, v, l, WaterRoughness);
    float f = FresnelDielectric(max(dot(h, v), 0.0), WaterIor);
    return d * g * f / max(4.0 * nDotV * nDotL, 0.001) * radiance * nDotL;
}

float3 WaterNormal(float2 position, float time)
{
    float dHdx = 0.0;
    float dHdz = 0.0;
    for (uint i = 0; i < 3; i++)
    {
        float phase = dot(position, WaveDirections[i]) * 2.5 + time * WaveSpeeds[i];
        float c = cos(phase) * WaveAmplitudes[i];
        dHdx += c * WaveDirections[i].x;
        dHdz += c * WaveDirections[i].y;
    }

    float3 n = normalize(float3(-dHdx, -dHdz, 1.0));
    n.xy *= g_Water.NormalStrength * 0.3;
    return normalize(n);
}

float2 ProjectToScreenUv(float3 position, out float w)
{
    float4 clip = mul(float4(position, 1.0), g_Frame.ViewProjection);
    w = clip.w;
    return NdcToScreenUv(clip.xy / clip.w);
}

float3 ReconstructWorldPosition(float2 uv, float depth)
{
    float4 world = mul(float4(ScreenUvToNdc(uv), depth, 1.0), g_Frame.InverseViewProjection);
    return world.xyz / world.w;
}

float SsrSceneDistance(Texture2D<float> sceneDepth, float2 uv)
{
    SamplerState pointClamp = SamplerDescriptorHeap[SamplerPointClamp];
    float depth = sceneDepth.SampleLevel(pointClamp, uv, 0.0);
    return distance(ReconstructWorldPosition(uv, depth), g_Frame.CameraPosition);
}

float4 TraceSsr(Texture2D<float> sceneDepth, float3 worldPosition, float3 reflectDir)
{
    SamplerState pointClamp = SamplerDescriptorHeap[SamplerPointClamp];
    float3 viewPosition = g_Frame.CameraPosition;
    float3 rayPosition = worldPosition + reflectDir * 0.2;
    float stepLength = 0.4;
    float3 previousPosition = rayPosition;

    [loop]
    for (int i = 0; i < SsrSteps; i++)
    {
        previousPosition = rayPosition;
        rayPosition += reflectDir * stepLength;
        stepLength = min(stepLength * 1.2, 8.0);

        float w;
        float2 uv = ProjectToScreenUv(rayPosition, w);
        if (w <= 0.0)
        {
            break;
        }

        if (any(uv < 0.0) || any(uv > 1.0))
        {
            break;
        }

        if (sceneDepth.SampleLevel(pointClamp, uv, 0.0) <= 0.0)
        {
            continue;
        }

        float rayDistance = distance(rayPosition, viewPosition);
        float sceneDistance = SsrSceneDistance(sceneDepth, uv);
        if (rayDistance > sceneDistance && rayDistance - sceneDistance < stepLength + 1.0)
        {
            float3 a = previousPosition;
            float3 b = rayPosition;
            for (int j = 0; j < SsrRefineSteps; j++)
            {
                float3 middle = (a + b) * 0.5;
                float middleW;
                float2 middleUv = ProjectToScreenUv(middle, middleW);
                if (distance(middle, viewPosition) > SsrSceneDistance(sceneDepth, middleUv))
                {
                    b = middle;
                }
                else
                {
                    a = middle;
                }
            }

            float hitW;
            float2 hitUv = ProjectToScreenUv(b, hitW);
            float2 edge = smoothstep(0.0, 0.12, hitUv) * smoothstep(1.0, 0.88, hitUv);
            Texture2D<float4> sceneColor = ResourceDescriptorHeap[g_Water.SceneColorIndex];
            SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
            return float4(sceneColor.SampleLevel(linearClamp, hitUv, 0.0).rgb, edge.x * edge.y);
        }
    }

    return 0.0;
}

float CalculateBedDistance(float3 worldPosition, float2 uv, float depth)
{
    return depth > 0.0 ? distance(worldPosition, ReconstructWorldPosition(uv, depth)) : WaterLongDistance;
}

float3 EvaluateSkyReflection(float3 r, float3 sunRadiance, float3 l, float sunHeight, float3 worldPosition, uint2 pixel)
{
    float3 skyReflection;
    if ((g_Frame.LightingFlags & IblFlag) != 0)
    {
        TextureCube<float4> prefilter = ResourceDescriptorHeap[g_Frame.PrefilterIndex];
        SamplerState trilinearClamp = SamplerDescriptorHeap[SamplerTrilinearClamp];
        skyReflection = prefilter.SampleLevel(trilinearClamp, r, 1.0).rgb * g_Frame.IblExposureScale;
    }
    else
    {
        float skyGradient = max(r.y, 0.0);
        float3 skyZenith = float3(0.1, 0.2, 0.4) * (sunHeight + 0.1);
        float3 skyHorizon = float3(0.3, 0.35, 0.45) * (sunHeight + 0.1);
        skyReflection = lerp(skyHorizon, skyZenith, pow(skyGradient, 0.8));
        skyReflection += sunRadiance * pow(max(dot(r, l), 0.0), 128.0) * sunHeight * 2.0;
    }

    OccupancyClipmap clipmap = CreateOccupancyClipmap(
        g_Frame.OccupancyIndex,
        g_Frame.OccupancyLevelCount,
        g_Frame.OccupancyLevel0,
        g_Frame.OccupancyLevel1,
        g_Frame.OccupancyLevel2);
    return skyReflection * EvaluateSkyVisibility(clipmap, worldPosition, float3(0.0, 1.0, 0.0), pixel, g_Frame.FrameIndex);
}

WaterOutput PSMain(WaterVaryings input)
{
    Texture2D<float> sceneDepth = ResourceDescriptorHeap[g_Water.SceneDepthIndex];
    float opaqueDepth = sceneDepth.Load(int3(input.Position.xy, 0));
    if (input.Position.z <= opaqueDepth)
    {
        discard;
    }

    float3 worldPosition = input.WorldPosition;
    float viewDistance = distance(g_Frame.CameraPosition, worldPosition);
    float3 v = (g_Frame.CameraPosition - worldPosition) / viewDistance;
    bool fromBelow = dot(input.Normal, v) < 0.0;

    float3 localNormal = WaterNormal(worldPosition.xz * 0.1, g_Frame.Time);
    float3 n = normalize(input.Tangent * localNormal.x + input.Bitangent * localNormal.y + input.Normal * localNormal.z);
    if (fromBelow)
    {
        n = -n;
    }

    float fresnel = FresnelDielectric(dot(n, v), fromBelow ? 1.0 / WaterIor : WaterIor);

    float3 sunRadiance = g_Frame.SunColor * g_Frame.SunIlluminance;
    float3 l = normalize(-g_Frame.SunDirection);
    float sunHeight = max(l.y, 0.0);
    float3 ambient = CalculateWaterAmbient(sunRadiance, sunHeight, (g_Frame.LightingFlags & IblFlag) != 0, g_Frame.IrradianceIndex, g_Frame.IblExposureScale);

    float2 uv = input.Position.xy * g_Frame.InverseScreenSize;
    float bedDistance = CalculateBedDistance(worldPosition, uv, opaqueDepth);
    float2 refractedUv = uv + n.xz * RefractionStrength * saturate(bedDistance / RefractionFadeDistance);
    SamplerState pointClamp = SamplerDescriptorHeap[SamplerPointClamp];
    float refractedDepth = sceneDepth.SampleLevel(pointClamp, refractedUv, 0.0);
    if (refractedDepth > input.Position.z)
    {
        refractedUv = uv;
        refractedDepth = opaqueDepth;
    }

    bedDistance = CalculateBedDistance(worldPosition, refractedUv, refractedDepth);
    Texture2D<float4> snapshot = ResourceDescriptorHeap[g_Water.SceneColorIndex];
    SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
    float3 refracted = snapshot.SampleLevel(linearClamp, refractedUv, 0.0).rgb;

    float3 color;
    if (fromBelow)
    {
        float3 reflection = CalculateWaterInScatter(WaterLongDistance, ambient);
        color = fresnel * reflection + (1.0 - fresnel) * refracted;
    }
    else
    {
        float3 r = reflect(-v, n);
        float3 reflection = EvaluateSkyReflection(r, sunRadiance, l, sunHeight, worldPosition, uint2(input.Position.xy));
        if ((g_Water.Flags & SsrFlag) != 0)
        {
            float4 ssr = TraceSsr(sceneDepth, worldPosition, r);
            reflection = lerp(reflection, ssr.rgb, ssr.a);
        }

        float3 transmitted = refracted * CalculateWaterTransmittance(bedDistance) + CalculateWaterInScatter(bedDistance, ambient);
        color = fresnel * reflection + (1.0 - fresnel) * transmitted;

        float shadow = 0.0;
        if (g_Frame.CascadeCount > 0 && length(sunRadiance) > 0.0)
        {
            Texture2DArray<float> shadowMap = ResourceDescriptorHeap[g_Frame.ShadowMapIndex];
            float4 lightSpacePosition = mul(float4(worldPosition, 1.0), g_Frame.ShadowMatrix0);
            shadow = CalcShadowCsm(
                shadowMap,
                lightSpacePosition,
                0,
                n,
                l,
                g_Frame.PenumbraScales.x,
                g_Frame.DepthRanges.x,
                g_Frame.ShadowMapTexelSize);
        }

        color += EvaluateHighlight(n, v, l, sunRadiance * (1.0 - shadow));

        float viewZ = mul(float4(worldPosition, 1.0), g_Frame.View).z;
        uint cluster = ClusterIndex(input.Position.xy, viewZ, g_Frame.ScreenSize);
        ByteAddressBuffer clusterCounts = ResourceDescriptorHeap[g_Frame.ClusterCountsIndex];
        ByteAddressBuffer clusterIndices = ResourceDescriptorHeap[g_Frame.ClusterIndicesIndex];
        uint lightCount = clusterCounts.Load(cluster * 4);
        for (uint i = 0; i < lightCount; i++)
        {
            uint lightIndex = clusterIndices.Load((cluster * ClusterMaxLightsPerCluster + i) * 4);
            PointLight light = LoadPointLight(g_Frame.ClusterLightsIndex, g_Frame.ClusterLightsByteOffset, lightIndex);
            float3 toLight;
            float3 radiance = PointLightRadiance(light, worldPosition, toLight);
            color += EvaluateHighlight(n, v, toLight, radiance);
        }
    }

    if ((g_Water.Flags & AerialPerspectiveFlag) != 0)
    {
        float4 aerialPerspective = SampleAerialPerspective(g_Water.AerialPerspectiveIndex, uv, viewDistance);
        color = ApplyAerialPerspective(color, aerialPerspective);
    }

    WaterOutput output;
    output.Color = float4(min(color, HalfPrecisionSceneCeiling), 1.0);
    output.Distance = viewDistance;
    return output;
}
