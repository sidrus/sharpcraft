#include "Common/Bindless.hlsli"
#include "Common/AerialPerspective.hlsli"
#include "Common/Samplers.hlsli"
#include "Common/Screen.hlsli"
#include "Common/Brdf.hlsli"
#include "Common/Shadows.hlsli"
#include "Common/Clusters.hlsli"
#include "Common/SkyVisibility.hlsli"
#include "Shared/FrameConstants.hlsli"
#include "Shared/WaterConstants.hlsli"

PASS_CONSTANTS(WaterConstants, g_Water);
CONSTANT_BUFFER(FrameConstants, g_Frame);

static const uint WaterVertexStride = 32;
static const uint NormalByteOffset = 20;
static const uint SsrFlag = 1;
static const uint AerialPerspectiveFlag = 2;
static const uint IblFlag = 1;

static const float WaterIor = 1.333;
static const float WaterRoughness = 0.02;
static const float3 WaterScatter = float3(0.02, 0.03, 0.04);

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

float FresnelWater(float cosTheta)
{
    float r = (1.0 - WaterIor) / (1.0 + WaterIor);
    float f0 = r * r;
    return f0 + (1.0 - f0) * pow(1.0 - cosTheta, 5.0);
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

float4 PSMain(WaterVaryings input) : SV_Target
{
    Texture2D<float> sceneDepth = ResourceDescriptorHeap[g_Water.SceneDepthIndex];
    float opaqueDepth = sceneDepth.Load(int3(input.Position.xy, 0));
    if (input.Position.z <= opaqueDepth)
    {
        discard;
    }

    float3 worldPosition = input.WorldPosition;
    float3 v = normalize(g_Frame.CameraPosition - worldPosition);
    bool useSsr = (g_Water.Flags & SsrFlag) != 0;

    float3 localNormal = WaterNormal(worldPosition.xz * 0.1, g_Frame.Time);
    float3 n = normalize(input.Tangent * localNormal.x + input.Bitangent * localNormal.y + input.Normal * localNormal.z);

    float nDotV = max(dot(n, v), 0.0);
    float fresnel = FresnelWater(nDotV);

    float3 sunRadiance = g_Frame.SunColor * g_Frame.SunIlluminance;
    float3 l = normalize(-g_Frame.SunDirection);
    float sunHeight = max(l.y, 0.0);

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

    float lightFactor = (1.0 - shadow) * sunHeight;
    float3 lightColor = sunRadiance * lightFactor;

    float3 moonDir = normalize(g_Frame.SunDirection);
    float sunVisible = saturate(l.y * 5.0);
    float moonIntensity = (1.0 - sunVisible) * 0.08;
    float3 moonLightColor = float3(0.4, 0.5, 0.7) * moonIntensity;

    float3 waterTint = float3(0.15, 0.25, 0.3);
    float depthFactor = pow(1.0 - nDotV, 3.0);
    float3 deepColor = float3(0.02, 0.08, 0.12);
    float vDotL = max(dot(v, -l), 0.0);
    float subsurfaceContribution = pow(vDotL, 4.0) * (1.0 - fresnel);
    float3 subsurface = WaterScatter * subsurfaceContribution * sunHeight;
    float3 baseWaterColor = lerp(waterTint, deepColor, depthFactor * 0.5) + subsurface;

    float3 h = normalize(v + l);
    float nDotL = max(dot(n, l), 0.0);
    float hDotV = max(dot(h, v), 0.0);
    float d = DistributionGgx(n, h, WaterRoughness);
    float g = GeometrySmithDirect(n, v, l, WaterRoughness);
    float3 f = FresnelWater(hDotV);
    float3 specular = (d * g * f) / max(4.0 * nDotV * nDotL, 0.001);
    float3 sunSpecular = specular * lightColor * nDotL;

    if (moonIntensity > 0.0)
    {
        float3 hm = normalize(v + moonDir);
        sunSpecular += DistributionGgx(n, hm, WaterRoughness) * 0.1 * moonLightColor;
    }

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
        float3 hp = normalize(v + toLight);
        sunSpecular += DistributionGgx(n, hp, WaterRoughness) * 0.5 * radiance;
    }

    float3 r = reflect(-v, n);
    float3 skyReflection;
    if ((g_Frame.LightingFlags & IblFlag) != 0)
    {
        TextureCube<float4> prefilter = ResourceDescriptorHeap[g_Frame.PrefilterIndex];
        SamplerState trilinearClamp = SamplerDescriptorHeap[SamplerTrilinearClamp];
        float reflectionLod = 1.0;
        skyReflection = prefilter.SampleLevel(trilinearClamp, r, reflectionLod).rgb;
        float3 distortedR = normalize(r + n * 0.05);
        float3 distortedReflection = prefilter.SampleLevel(trilinearClamp, distortedR, reflectionLod).rgb;
        skyReflection = lerp(skyReflection, distortedReflection, 0.25) * g_Frame.IblExposureScale;
    }
    else
    {
        float skyGradient = max(r.y, 0.0);
        float3 skyZenith = float3(0.1, 0.2, 0.4) * (sunHeight + 0.1);
        float3 skyHorizon = float3(0.3, 0.35, 0.45) * (sunHeight + 0.1);
        skyReflection = lerp(skyHorizon, skyZenith, pow(skyGradient, 0.8));

        float sunReflection = pow(max(dot(r, l), 0.0), 128.0);
        skyReflection += sunRadiance * sunReflection * sunHeight * 2.0;

        float horizonGlow = pow(1.0 - abs(r.y), 4.0);
        skyReflection += float3(0.8, 0.5, 0.3) * horizonGlow * sunHeight * 0.2;
    }

    OccupancyClipmap clipmap = CreateOccupancyClipmap(
        g_Frame.OccupancyIndex,
        g_Frame.OccupancyLevelCount,
        g_Frame.OccupancyLevel0,
        g_Frame.OccupancyLevel1,
        g_Frame.OccupancyLevel2);
    skyReflection *= EvaluateSkyVisibility(clipmap, worldPosition, float3(0.0, 1.0, 0.0), uint2(input.Position.xy), g_Frame.FrameIndex);

    if (useSsr)
    {
        float4 ssr = TraceSsr(sceneDepth, worldPosition, r);
        skyReflection = lerp(skyReflection, ssr.rgb, ssr.a);
    }

    float waterDepth = 0.0;
    if (useSsr && opaqueDepth > 0.0)
    {
        float2 uv = input.Position.xy * g_Frame.InverseScreenSize;
        waterDepth = max(distance(worldPosition, ReconstructWorldPosition(uv, opaqueDepth)), 0.0);
    }
    float depthOpacity = 1.0 - exp(-waterDepth * 0.35);

    float3 diffuse = baseWaterColor * (lightColor + moonLightColor + 0.02) * 0.3;
    diffuse = lerp(diffuse, deepColor * (lightColor + 0.05), depthOpacity * 0.6);
    float3 reflection = skyReflection * fresnel;
    float3 waterColor = diffuse + reflection + sunSpecular;
    if ((g_Water.Flags & AerialPerspectiveFlag) != 0)
    {
        float2 screenUv = input.Position.xy * g_Frame.InverseScreenSize;
        float4 aerialPerspective = SampleAerialPerspective(g_Water.AerialPerspectiveIndex, screenUv, distance(worldPosition, g_Frame.CameraPosition));
        waterColor = ApplyAerialPerspective(waterColor, aerialPerspective);
    }

    float baseAlpha = lerp(0.45, 0.9, fresnel);
    baseAlpha = lerp(baseAlpha, 0.96, depthOpacity);
    float depthTransparency = 1.0 - exp(-depthFactor * 0.5);
    baseAlpha = lerp(baseAlpha, baseAlpha * 1.2, depthTransparency);
    baseAlpha = lerp(baseAlpha, baseAlpha * 1.3, shadow * 0.3);
    baseAlpha = lerp(baseAlpha, 0.75, (1.0 - sunHeight) * 0.3);
    float foamFactor = pow(1.0 - nDotV, 8.0);
    baseAlpha = lerp(baseAlpha, 0.95, foamFactor * 0.3);

    return float4(min(waterColor, HalfPrecisionSceneCeiling), clamp(baseAlpha, 0.4, 0.97));
}
