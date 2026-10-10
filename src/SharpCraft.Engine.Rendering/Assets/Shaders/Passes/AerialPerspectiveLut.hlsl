#include "Common/Bindless.hlsli"
#include "Common/AerialPerspective.hlsli"
#include "Common/Atmosphere.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Common/Screen.hlsli"
#include "Shared/FrameConstants.hlsli"

PASS_CONSTANTS(AtmosphereConstants, g_Atmosphere);
CONSTANT_BUFFER(FrameConstants, g_Frame);

static const int AerialPerspectiveSteps = 32;

float3 MarchDirection(float2 uv)
{
    float4 middle = mul(float4(ScreenUvToNdc(uv), 0.5, 1.0), g_Frame.InverseViewProjection);
    float3 view = normalize(middle.xyz / middle.w - g_Frame.CameraPosition);
    float3 marched = float3(view.x, max(view.y, 0.0), view.z);
    return dot(marched, marched) > 1e-8 ? normalize(marched) : float3(1.0, 0.0, 0.0);
}

float4 PSMain(FullscreenVaryings input) : SV_Target
{
    uint2 texel = uint2(input.Position.xy);
    uint sliceSize = uint(AERIAL_PERSPECTIVE_SLICE_SIZE);
    uint slice = texel.x / sliceSize;
    float2 uv = (float2(texel.x % sliceSize, texel.y) + 0.5) / AERIAL_PERSPECTIVE_SLICE_SIZE;
    float distance = float(slice + 1) * AERIAL_PERSPECTIVE_SLICE_DEPTH;

    ScatteredLuminance scattered = IntegrateScatteredLuminance(
        float3(0.0, VIEWER_RADIUS, 0.0),
        MarchDirection(uv),
        g_Atmosphere.ToSun,
        distance,
        AerialPerspectiveSteps,
        g_Atmosphere);
    return float4(scattered.Luminance * g_Atmosphere.SunIlluminance, dot(scattered.Transmittance, 1.0 / 3.0));
}
