#include "Common/Bindless.hlsli"
#include "Common/Ibl.hlsli"
#include "Shared/IblIrradianceConstants.hlsli"

PASS_CONSTANTS(IblIrradianceConstants, g_Irradiance);

static const float IrradianceSampleDelta = 0.025;

[numthreads(8, 8, 1)]
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= g_Irradiance.Size || id.y >= g_Irradiance.Size)
    {
        return;
    }

    TextureCube<float4> environment = ResourceDescriptorHeap[g_Irradiance.SourceIndex];
    SamplerState trilinearClamp = SamplerDescriptorHeap[SamplerTrilinearClamp];

    float2 uv = (float2(id.xy) + 0.5) / float(g_Irradiance.Size);
    float3 n = CubeDirection(id.z, uv);
    float3 up = float3(0.0, 1.0, 0.0);
    float3 right = normalize(cross(up, n));
    up = normalize(cross(n, right));

    float3 irradiance = float3(0.0, 0.0, 0.0);
    float sampleCount = 0.0;

    [loop]
    for (float phi = 0.0; phi < 2.0 * PI; phi += IrradianceSampleDelta)
    {
        [loop]
        for (float theta = 0.0; theta < 0.5 * PI; theta += IrradianceSampleDelta)
        {
            float3 tangentSample = float3(sin(theta) * cos(phi), sin(theta) * sin(phi), cos(theta));
            float3 sampleVector = tangentSample.x * right + tangentSample.y * up + tangentSample.z * n;
            irradiance += environment.SampleLevel(trilinearClamp, sampleVector, g_Irradiance.SourceMip).rgb * cos(theta) * sin(theta);
            sampleCount++;
        }
    }

    irradiance = PI * irradiance * (1.0 / sampleCount);

    RWTexture2DArray<float4> output = ResourceDescriptorHeap[g_Irradiance.OutputIndex];
    output[id] = float4(irradiance, 1.0);
}
