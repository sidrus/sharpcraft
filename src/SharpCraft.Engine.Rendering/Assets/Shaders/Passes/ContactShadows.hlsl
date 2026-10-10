#include "Common/Bindless.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Common/Math.hlsli"
#include "Common/Samplers.hlsli"
#include "Common/Screen.hlsli"
#include "Shared/ContactShadowConstants.hlsli"
#include "Shared/FrameConstants.hlsli"

PASS_CONSTANTS(ContactShadowConstants, g_Contact);
CONSTANT_BUFFER(FrameConstants, g_Frame);

static const float ContactShadowBiasPerMeter = 0.01;

float PSMain(FullscreenVaryings input) : SV_Target
{
    Texture2D<float> depthTexture = ResourceDescriptorHeap[g_Contact.DepthIndex];
    float depth = depthTexture.Load(int3(int2(input.Position.xy), 0));
    if (depth <= 0.0)
    {
        return 1.0;
    }

    SamplerState pointClamp = SamplerDescriptorHeap[SamplerPointClamp];
    float4 world = mul(float4(input.Ndc, depth, 1.0), g_Frame.InverseViewProjection);
    float3 origin = world.xyz / world.w;
    float3 toSun = normalize(-g_Frame.SunDirection);
    float stepLength = g_Contact.RayLength / float(g_Contact.StepCount + 1);
    float dither = frac(CalculateInterleavedGradientNoise(input.Position.xy) + g_Contact.FrameJitter);

    for (uint s = 1; s <= g_Contact.StepCount; s++)
    {
        float3 position = origin + toSun * ((float(s) + dither) * stepLength);
        float4 clip = mul(float4(position, 1.0), g_Frame.ViewProjection);
        if (clip.w <= 0.0)
        {
            break;
        }

        float3 ndc = clip.xyz / clip.w;
        float2 uv = NdcToScreenUv(ndc.xy);
        if (any(uv < 0.0) || any(uv > 1.0))
        {
            break;
        }

        float sceneDepth = depthTexture.SampleLevel(pointClamp, uv, 0);
        if (sceneDepth <= 0.0)
        {
            continue;
        }

        float stepDistance = g_Frame.Near / ndc.z;
        float sceneDistance = g_Frame.Near / sceneDepth;
        float inFront = stepDistance - sceneDistance;
        if (inFront > ContactShadowBiasPerMeter * stepDistance && inFront <= g_Contact.Thickness)
        {
            return 0.0;
        }
    }

    return 1.0;
}
