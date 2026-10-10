#include "Common/Bindless.hlsli"
#include "Common/Ibl.hlsli"

struct CubeConventionConstants
{
    uint SourceIndex;
    uint OutputIndex;
    uint Size;
};

PASS_CONSTANTS(CubeConventionConstants, Constants);

static const uint FaceCount = 6;

float3 TexelDirection(uint3 id)
{
    return CubeDirection(id.z, (float2(id.xy) + 0.5) / float(Constants.Size));
}

[numthreads(8, 8, 1)]
void CSWrite(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Constants.Size || id.y >= Constants.Size || id.z >= FaceCount)
    {
        return;
    }

    RWTexture2DArray<float4> output = ResourceDescriptorHeap[Constants.OutputIndex];
    output[id] = float4(TexelDirection(id), 1.0);
}

[numthreads(8, 8, 1)]
void CSSample(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Constants.Size || id.y >= Constants.Size || id.z >= FaceCount)
    {
        return;
    }

    TextureCube<float4> source = ResourceDescriptorHeap[Constants.SourceIndex];
    SamplerState pointClamp = SamplerDescriptorHeap[SamplerPointClamp];
    RWTexture2DArray<float4> output = ResourceDescriptorHeap[Constants.OutputIndex];
    output[id] = source.SampleLevel(pointClamp, TexelDirection(id), 0.0);
}
