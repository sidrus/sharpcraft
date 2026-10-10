#include "Common/Bindless.hlsli"
#include "Common/Ibl.hlsli"

struct FurnaceConstants
{
    float3 Albedo;
    float Metallic;
    float Roughness;
    uint IrradianceIndex;
    uint PrefilterIndex;
    uint DfgIndex;
    uint OutputIndex;
};

PASS_CONSTANTS(FurnaceConstants, Constants);

static const float MaxReflectionLod = 4.0;

[numthreads(1, 1, 1)]
void CSMain()
{
    float3 n = float3(0.0, 0.0, 1.0);
    float3 v = float3(0.0, 0.0, 1.0);

    float3 ambient = EvaluateIbl(
        n,
        n,
        v,
        Constants.Albedo,
        lerp(float3(0.04, 0.04, 0.04), Constants.Albedo, Constants.Metallic),
        Constants.Metallic,
        Constants.Roughness,
        1.0,
        Constants.IrradianceIndex,
        Constants.PrefilterIndex,
        Constants.DfgIndex,
        MaxReflectionLod);

    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(float4(ambient, 1.0)));
}
