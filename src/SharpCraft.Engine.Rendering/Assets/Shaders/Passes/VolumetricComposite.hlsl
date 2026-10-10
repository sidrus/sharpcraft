#include "Common/Bindless.hlsli"
#include "Common/Fullscreen.hlsli"
#include "Shared/VolumetricCompositeConstants.hlsli"

PASS_CONSTANTS(VolumetricCompositeConstants, g_Composite);

static const float SkyDistance = 1e8;

float LinearizeReversedDepth(float depth)
{
    return depth <= 0.0 ? SkyDistance : g_Composite.Near / depth;
}

float LoadDistance(Texture2D<float> sceneDepth, float2 uv, uint2 fullSize)
{
    uint2 texel = min(uint2(uv * float2(fullSize)), fullSize - 1);
    return LinearizeReversedDepth(sceneDepth.Load(int3(texel, 0)));
}

float4 PSMain(FullscreenVaryings input) : SV_Target
{
    Texture2D<float4> scatter = ResourceDescriptorHeap[g_Composite.ScatterIndex];
    Texture2D<float> sceneDepth = ResourceDescriptorHeap[g_Composite.DepthIndex];

    uint2 fullSize;
    sceneDepth.GetDimensions(fullSize.x, fullSize.y);
    uint2 halfSize;
    scatter.GetDimensions(halfSize.x, halfSize.y);

    float referenceDistance = LinearizeReversedDepth(sceneDepth.Load(int3(input.Position.xy, 0)));

    float2 coord = input.Uv * float2(halfSize) - 0.5;
    float2 base = floor(coord);
    float2 f = coord - base;

    const int2 offsets[4] = { int2(0, 0), int2(1, 0), int2(0, 1), int2(1, 1) };
    float bilinear[4] =
    {
        (1.0 - f.x) * (1.0 - f.y),
        f.x * (1.0 - f.y),
        (1.0 - f.x) * f.y,
        f.x * f.y
    };

    float4 sum = 0.0;
    float weightSum = 0.0;
    for (int i = 0; i < 4; i++)
    {
        int2 texel = clamp(int2(base) + offsets[i], 0, int2(halfSize) - 1);
        float2 uv = (float2(texel) + 0.5) / float2(halfSize);
        float sampleDistance = LoadDistance(sceneDepth, uv, fullSize);
        float depthWeight = exp(-abs(referenceDistance - sampleDistance) / (0.1 * referenceDistance + 1.0));
        float weight = bilinear[i] * depthWeight + 1e-5;
        sum += scatter.Load(int3(texel, 0)) * weight;
        weightSum += weight;
    }

    return sum / weightSum;
}
