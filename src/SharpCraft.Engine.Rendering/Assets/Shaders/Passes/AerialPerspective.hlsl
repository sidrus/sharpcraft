#include "Common/Bindless.hlsli"
#include "Common/AerialPerspective.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Shared/AerialPerspectiveConstants.hlsli"
#include "Shared/FrameConstants.hlsli"

PASS_CONSTANTS(AerialPerspectiveConstants, g_Composite);
CONSTANT_BUFFER(FrameConstants, g_Frame);

float4 PSMain(FullscreenVaryings input) : SV_Target
{
    Texture2D<float> sceneDepth = ResourceDescriptorHeap[g_Composite.DepthIndex];
    float depth = sceneDepth.Load(int3(input.Position.xy, 0));
    if (depth <= 0.0)
    {
        return AERIAL_PERSPECTIVE_NONE;
    }

    float4 world = mul(float4(input.Ndc, depth, 1.0), g_Frame.InverseViewProjection);
    float distance = length(world.xyz / world.w - g_Frame.CameraPosition);
    return SampleAerialPerspective(g_Composite.AtlasIndex, input.Uv, distance);
}
