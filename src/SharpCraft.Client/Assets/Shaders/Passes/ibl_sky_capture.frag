#version 450 core
out vec4 FragColor;

in vec3 LocalPos;

uniform vec3 sunDir;
uniform vec3 sunColor;
uniform float sunIlluminance;
uniform float nightSkyLuminance;
uniform float mieG;

#include "../Common/math.glsl"
#include "../Common/atmosphere.glsl"

// Captures the sky dome radiance for IBL (research §4.2) from the same entry point the visible
// skybox draws, so reflections and ambient match the sky exactly. The sun disk and stars are left
// out: they would inject fireflies into the irradiance and prefilter integrals.
void main() {
    vec3 V = normalize(LocalPos);
    vec3 sunDirection = normalize(sunDir);

    vec3 sky = skyRadiance(V, sunDirection, sunColor * sunIlluminance, mieG, 16);
    sky += nightSkyRadiance(V, nightSkyLuminance);

    FragColor = vec4(sky, 1.0);
}
