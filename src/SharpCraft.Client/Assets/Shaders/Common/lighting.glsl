#ifndef LIGHTING_GLSL
#define LIGHTING_GLSL

#include "math.glsl"
#include "BRDF.glsl"

// ============================================================================
// Analytic (punctual) PBR lighting — Cook-Torrance specular + Lambert diffuse
// (research §3.1–§3.2, §4.1). Single-scatter; multi-scatter energy compensation
// arrives with the DFG LUT in the IBL round (§3.3/§6).
// ============================================================================

vec3 CalcPBRLighting(vec3 L, vec3 V, vec3 N, vec3 F0, vec3 albedo, float metallic, float roughness, vec3 lightColor) {
    vec3 H = normalize(V + L);
    float NoV = max(dot(N, V), 1e-4);
    float NoL = max(dot(N, L), 1e-4);
    float VoH = max(dot(V, H), 0.0);

    float alpha = roughness * roughness; // GGX α

    // Specular = D · V · F  (V folds in the 1/(4·NoV·NoL) denominator).
    float D   = DistributionGGX(N, H, roughness);
    float Vis = V_SmithGGXCorrelated(NoV, NoL, alpha);
    vec3  F   = fresnelSchlick(VoH, F0);
    vec3 specular = D * Vis * F;

    // Lambert diffuse. Metals have no diffuse; (1 - F) keeps diffuse+specular energy-conserving.
    vec3 kD = (vec3(1.0) - F) * (1.0 - metallic);
    vec3 diffuse = kD * albedo / PI;

    return (diffuse + specular) * lightColor * NoL;
}

// ============================================================================
// Image-based lighting — split-sum with Fdez-Aguera multi-scatter compensation
// (research §3.3, §4.2–§4.3, §6). Energy conserving: a uniform environment of
// radiance L returns L for an albedo-1 surface at every roughness.
// ============================================================================

vec3 EvaluateIBL(vec3 N, vec3 geometricNormal, vec3 V, vec3 albedo, float metallic, float roughness,
                 float ao, samplerCube irradianceMap, samplerCube prefilterMap, sampler2D brdfLUT) {
    const float MAX_REFLECTION_LOD = 4.0;

    vec3 F0 = mix(vec3(0.04), albedo, metallic);
    float NoV = max(dot(N, V), 1e-4);
    vec3 F = fresnelSchlickRoughness(NoV, F0, roughness);

    vec2 dfg = texture(brdfLUT, vec2(NoV, roughness)).rg;

    vec3 R = reflect(-V, N);
    vec3 prefiltered = textureLod(prefilterMap, R, roughness * MAX_REFLECTION_LOD).rgb;
    vec3 singleScatter = F * dfg.x + dfg.y;

    float Ess = dfg.x + dfg.y;
    vec3 Favg = F0 + (vec3(1.0) - F0) / 21.0;
    vec3 multiScatter = singleScatter * Favg * (1.0 - Ess) / max(vec3(1.0) - Favg * (1.0 - Ess), vec3(1e-4));
    vec3 specular = prefiltered * (singleScatter + multiScatter);

    vec3 kD = (vec3(1.0) - (singleScatter + multiScatter)) * (1.0 - metallic);
    vec3 diffuse = texture(irradianceMap, N).rgb * albedo * kD;

    float specOcc = computeSpecularAO(NoV, ao, roughness);
    float horizon = clamp(1.0 + dot(R, normalize(geometricNormal)), 0.0, 1.0);
    specular *= specOcc * horizon * horizon;

    return (diffuse + specular) * ao;
}

#endif
