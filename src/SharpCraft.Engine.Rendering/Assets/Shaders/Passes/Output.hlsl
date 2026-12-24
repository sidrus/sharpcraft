#include "Common/Bindless.hlsli"
#include "Common/Samplers.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Common/Exposure.hlsli"
#include "Common/LocalExposure.hlsli"
#include "Shared/OutputConstants.hlsli"

PASS_CONSTANTS(OutputConstants, g_Output);

static const float HDR_MAX = 65504.0;

static const uint OutputBloom = 1;
static const uint OutputLocalExposure = 2;
static const uint OutputUpscale = 4;
static const float3 LuminanceWeights = float3(0.2126, 0.7152, 0.0722);

static const float3 UnderwaterTint = float3(0.0, 0.4, 0.8);
static const float UnderwaterTintAmount = 0.4;
static const float UnderwaterWobbleAmplitude = 0.001;

static const float3x3 AcesInputMatrix =
{
    0.59719, 0.07600, 0.02840,
    0.35458, 0.90834, 0.13383,
    0.04823, 0.01566, 0.83777
};

static const float3x3 AcesOutputMatrix =
{
    1.60475, -0.10208, -0.00327,
    -0.53108, 1.10813, -0.07276,
    -0.07367, -0.00605, 1.07602
};

float3 RrtAndOdtFit(float3 v)
{
    float3 a = v * (v + 0.0245786) - 0.000090537;
    float3 b = v * (0.983729 * v + 0.4329510) + 0.238081;
    return a / b;
}

float3 ToneMapAcesHill(float3 color)
{
    color = mul(color, AcesInputMatrix);
    color = RrtAndOdtFit(color);
    color = mul(color, AcesOutputMatrix);
    return saturate(color);
}

float3 LinearToSrgb(float3 c)
{
    c = saturate(c);
    float3 lo = c * 12.92;
    float3 hi = 1.055 * pow(c, 1.0 / 2.4) - 0.055;
    return select(c <= 0.0031308, lo, hi);
}

float3 SanitizeHdr(float3 color)
{
    return clamp(select(isnan(color), HDR_MAX, color), 0.0, HDR_MAX);
}

float Hash12(float2 p)
{
    float3 p3 = frac(p.xyx * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float3 DitherTpdf(float2 fragCoord)
{
    float3 r0 = float3(Hash12(fragCoord), Hash12(fragCoord + 17.0), Hash12(fragCoord + 41.0));
    float3 r1 = float3(Hash12(fragCoord + 113.0), Hash12(fragCoord + 71.0), Hash12(fragCoord + 29.0));
    return (r0 - r1) * (1.5 / 255.0);
}

float2 ApplyUnderwaterWobble(float2 uv)
{
    float phase = g_Output.Time * 2.0;
    float bottomUpY = 1.0 - uv.y;
    float x = uv.x + sin(bottomUpY * 10.0 + phase) * UnderwaterWobbleAmplitude;
    bottomUpY += cos(x * 10.0 + phase) * UnderwaterWobbleAmplitude;
    return float2(x, 1.0 - bottomUpY);
}

float4 PSMain(FullscreenVaryings input) : SV_Target
{
    bool underwater = g_Output.Underwater != 0;
    float2 uv = underwater ? ApplyUnderwaterWobble(input.Uv) : input.Uv;

    Texture2D<float4> scene = ResourceDescriptorHeap[g_Output.SceneTextureIndex];
    SamplerState sceneSampler = SamplerDescriptorHeap[(g_Output.Flags & OutputUpscale) != 0 ? SamplerLinearClamp : SamplerPointClamp];
    float3 color = scene.SampleLevel(sceneSampler, uv, 0.0).rgb;

    if ((g_Output.Flags & OutputBloom) != 0)
    {
        Texture2D<float4> bloom = ResourceDescriptorHeap[g_Output.BloomIndex];
        SamplerState linearClamp = SamplerDescriptorHeap[SamplerLinearClamp];
        color = lerp(color, bloom.SampleLevel(linearClamp, uv, 0.0).rgb, g_Output.BloomStrength);
    }

    float exposure = LoadExposure(g_Output.ExposureIndex) * g_Output.Exposure;
    if ((g_Output.Flags & OutputLocalExposure) != 0)
    {
        Texture2D<float> frameLevel = ResourceDescriptorHeap[g_Output.LocalFrameIndex];
        float regionLog = SampleBaseLayer(g_Output.LocalRegionIndex, uv);
        float frameLog = frameLevel.Load(int3(0, 0, 0));
        float pixelLog = log2(max(dot(color, LuminanceWeights), 1e-4));
        exposure *= CalculateLocalExposureGain(regionLog, frameLog, pixelLog, g_Output.LocalStrength);
    }

    color *= exposure;

    if (underwater)
    {
        color = lerp(color, UnderwaterTint, UnderwaterTintAmount);
    }

    float3 display = LinearToSrgb(ToneMapAcesHill(SanitizeHdr(color)));
    display += DitherTpdf(input.Position.xy);

    return float4(display, 1.0);
}
