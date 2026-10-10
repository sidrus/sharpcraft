#pragma once

struct LabPbrNormal
{
    float3 Normal;
    float AmbientOcclusion;
    float Height;
};

struct LabPbrSpecular
{
    float PerceptualRoughness;
    float3 F0;
    float Metallic;
    float Emission;
};

LabPbrNormal DecodeLabPbrNormal(float4 texel)
{
    float x = texel.r * 2.0 - 1.0;
    float y = 1.0 - texel.g * 2.0;
    float z = sqrt(saturate(1.0 - x * x - y * y));

    LabPbrNormal decoded;
    decoded.Normal = normalize(float3(x, y, z));
    decoded.AmbientOcclusion = texel.b;
    decoded.Height = texel.a;
    return decoded;
}

LabPbrSpecular DecodeLabPbrSpecular(float4 texel, float3 albedo)
{
    float f0Code = round(texel.g * 255.0);
    float emissionCode = round(texel.a * 255.0);
    bool metal = f0Code >= 230.0;

    LabPbrSpecular decoded;
    decoded.PerceptualRoughness = 1.0 - texel.r;
    decoded.Metallic = metal ? 1.0 : 0.0;
    decoded.F0 = metal ? albedo : (f0Code / 255.0).xxx;
    decoded.Emission = emissionCode < 255.0 ? emissionCode / 254.0 : 0.0;
    return decoded;
}
