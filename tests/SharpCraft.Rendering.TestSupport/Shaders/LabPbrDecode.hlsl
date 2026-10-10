#include "Common/Bindless.hlsli"
#include "Common/LabPbr.hlsli"

struct LabPbrDecodeConstants
{
    float4 NormalTexel;
    float4 SpecularTexel;
    float3 Albedo;
    uint OutputIndex;
};

PASS_CONSTANTS(LabPbrDecodeConstants, Constants);

void Store(float4 value)
{
    RWByteAddressBuffer output = ResourceDescriptorHeap[Constants.OutputIndex];
    output.Store4(0, asuint(value));
}

[numthreads(1, 1, 1)]
void CSNormal()
{
    LabPbrNormal decoded = DecodeLabPbrNormal(Constants.NormalTexel);
    Store(float4(decoded.Normal, decoded.AmbientOcclusion));
}

[numthreads(1, 1, 1)]
void CSSurface()
{
    LabPbrNormal normal = DecodeLabPbrNormal(Constants.NormalTexel);
    LabPbrSpecular specular = DecodeLabPbrSpecular(Constants.SpecularTexel, Constants.Albedo);
    Store(float4(normal.Height, specular.PerceptualRoughness, specular.Metallic, specular.Emission));
}

[numthreads(1, 1, 1)]
void CSF0()
{
    LabPbrSpecular decoded = DecodeLabPbrSpecular(Constants.SpecularTexel, Constants.Albedo);
    Store(float4(decoded.F0, 0.0));
}
