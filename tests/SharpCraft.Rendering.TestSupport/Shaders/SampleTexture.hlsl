#include "Common/Bindless.hlsli"

struct SampleTextureConstants
{
    uint SourceIndex;
    uint SamplerIndex;
    uint OutputIndex;
    uint ProbeBufferIndex;
    uint ProbeByteOffset;
    uint ProbeCount;
};

PASS_CONSTANTS(SampleTextureConstants, Constants);

float4 LoadProbe(uint index)
{
    ByteAddressBuffer probes = ResourceDescriptorHeap[Constants.ProbeBufferIndex];
    return asfloat(probes.Load4(Constants.ProbeByteOffset + index * 16));
}

[numthreads(64, 1, 1)]
void CSSample(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Constants.ProbeCount)
    {
        return;
    }

    float4 probe = LoadProbe(id.x);
    Texture2D<float4> source = ResourceDescriptorHeap[Constants.SourceIndex];
    SamplerState filter = SamplerDescriptorHeap[Constants.SamplerIndex];
    RWTexture2D<float4> output = ResourceDescriptorHeap[Constants.OutputIndex];
    output[uint2(id.x, 0)] = source.SampleLevel(filter, probe.xy, probe.z);
}

[numthreads(64, 1, 1)]
void CSSampleCompare(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Constants.ProbeCount)
    {
        return;
    }

    float4 probe = LoadProbe(id.x);
    Texture2D<float> source = ResourceDescriptorHeap[Constants.SourceIndex];
    SamplerComparisonState comparison = SamplerDescriptorHeap[Constants.SamplerIndex];
    RWTexture2D<float4> output = ResourceDescriptorHeap[Constants.OutputIndex];
    output[uint2(id.x, 0)] = float4(source.SampleCmpLevelZero(comparison, probe.xy, probe.w), 0.0, 0.0, 1.0);
}
