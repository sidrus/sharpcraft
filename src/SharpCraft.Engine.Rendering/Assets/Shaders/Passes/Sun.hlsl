#include "Common/Bindless.hlsli"
#include "Shared/FrameConstants.hlsli"
#include "Shared/SunConstants.hlsli"

PASS_CONSTANTS(SunConstants, g_Sun);
CONSTANT_BUFFER(FrameConstants, g_Frame);

static const float BillboardDistance = 100.0;

static const float2 BillboardCorners[6] =
{
    float2(-1.0, 1.0),
    float2(-1.0, -1.0),
    float2(1.0, -1.0),
    float2(-1.0, 1.0),
    float2(1.0, -1.0),
    float2(1.0, 1.0)
};

struct SunVaryings
{
    float4 Position : SV_Position;
    float2 TexCoord : TEXCOORD0;
    float3 WorldDir : TEXCOORD1;
};

SunVaryings VSMain(uint vertexId : SV_VertexID)
{
    float2 corner = BillboardCorners[vertexId];
    float3 toSun = g_Sun.ToSun;

    float3 up = abs(toSun.y) > 0.99 ? float3(0.0, 0.0, 1.0) : float3(0.0, 1.0, 0.0);
    float3 right = normalize(cross(up, toSun));
    up = cross(toSun, right);

    float3 pos = toSun * BillboardDistance + (corner.x * right + corner.y * up) * g_Sun.Size;
    float4 clipPos = mul(float4(pos + g_Frame.CameraPosition, 1.0), g_Frame.ViewProjection);

    SunVaryings output;
    output.Position = float4(clipPos.xy, 0.0, clipPos.w);
    output.TexCoord = corner * 0.5 + 0.5;
    output.WorldDir = pos;
    return output;
}

float4 PSMain(SunVaryings input) : SV_Target
{
    float horizon = smoothstep(-0.004, 0.004, normalize(input.WorldDir).y);
    if (horizon <= 0.0)
    {
        discard;
    }

    float dist = length(input.TexCoord - 0.5);
    if (dist > 0.5)
    {
        discard;
    }

    float alpha = smoothstep(0.5, 0.49, dist) * g_Sun.ElevationFade * horizon;
    float3 tint = lerp(float3(1.0, 0.5, 0.25), g_Sun.Color, smoothstep(0.0, 0.25, g_Sun.Elevation));

    return float4(tint * g_Sun.Luminance, alpha);
}
