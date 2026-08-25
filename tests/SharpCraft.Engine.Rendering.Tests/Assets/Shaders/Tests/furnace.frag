#version 460 core
out vec4 FragColor;

in vec2 TexCoords;

#include "../Common/lighting.glsl"

uniform samplerCube irradianceMap;
uniform samplerCube prefilterMap;
uniform sampler2D brdfLUT;
uniform vec3 albedo;
uniform float metallic;
uniform float roughness;

void main() {
    vec3 N = vec3(0.0, 0.0, 1.0);
    vec3 V = vec3(0.0, 0.0, 1.0);

    vec3 ambient = EvaluateIBL(N, N, V, albedo, metallic, roughness, 1.0,
                               irradianceMap, prefilterMap, brdfLUT);

    FragColor = vec4(ambient, 1.0);
}
