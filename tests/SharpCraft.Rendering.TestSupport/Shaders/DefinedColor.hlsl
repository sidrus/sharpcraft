#include "Common/Bindless.hlsli"
#include "Common/Fullscreen.hlsli"

struct DefinedColorConstants
{
    float4 Scale;
};

PASS_CONSTANTS(DefinedColorConstants, Constants);

float4 PSMain(FullscreenVaryings input) : SV_Target
{
    return FILL_COLOR * Constants.Scale;
}
