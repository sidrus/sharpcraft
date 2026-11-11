#include "Common/Bindless.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Common/Screen.hlsli"
#include "Common/WaterMedium.hlsli"
#include "Shared/FrameConstants.hlsli"
#include "Shared/UnderwaterMediumConstants.hlsli"

PASS_CONSTANTS(UnderwaterMediumConstants, g_Medium);
CONSTANT_BUFFER(FrameConstants, g_Frame);

static const uint WaterDistanceFlag = 1;
static const uint IblFlag = 1;

float CalculateOpaqueDistance(float2 uv, float depth)
{
    if (depth <= 0.0)
    {
        return WaterLongDistance;
    }

    float4 world = mul(float4(ScreenUvToNdc(uv), depth, 1.0), g_Frame.InverseViewProjection);
    return distance(world.xyz / world.w, g_Frame.CameraPosition);
}

float4 PSMain(FullscreenVaryings input) : SV_Target
{
    int3 texel = int3(input.Position.xy, 0);
    float waterDistance = 0.0;
    if ((g_Medium.Flags & WaterDistanceFlag) != 0)
    {
        Texture2D<float> waterDistances = ResourceDescriptorHeap[g_Medium.WaterDistanceIndex];
        waterDistance = waterDistances.Load(texel);
    }

    float d = waterDistance;
    if (d <= 0.0)
    {
        Texture2D<float> sceneDepth = ResourceDescriptorHeap[g_Medium.SceneDepthIndex];
        d = CalculateOpaqueDistance(input.Position.xy * g_Frame.InverseScreenSize, sceneDepth.Load(texel));
    }

    float3 sunRadiance = g_Frame.SunColor * g_Frame.SunIlluminance;
    float sunHeight = max(-normalize(g_Frame.SunDirection).y, 0.0);
    float3 ambient = CalculateWaterAmbient(sunRadiance, sunHeight, (g_Frame.LightingFlags & IblFlag) != 0, g_Frame.IrradianceIndex, g_Frame.IblExposureScale);

    Texture2D<float4> snapshot = ResourceDescriptorHeap[g_Medium.SnapshotIndex];
    float3 scene = snapshot.Load(texel).rgb;
    return float4(scene * CalculateWaterTransmittance(d) + CalculateWaterInScatter(d, ambient), 1.0);
}
