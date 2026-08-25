#version 460 core
out vec4 FragColor;

in vec2 TexCoords;

#include "../Common/atmosphere.glsl"
#include "../Common/ibl_common.glsl"

uniform vec3 sunDirection;
uniform vec3 sunIlluminance;
uniform float mieG;

const uint SAMPLE_COUNT = 4096u;

void main() {
    vec3 illuminance = vec3(0.0);

    for (uint i = 0u; i < SAMPLE_COUNT; i++) {
        vec2 Xi = Hammersley(i, SAMPLE_COUNT);
        float cosTheta = sqrt(1.0 - Xi.x);
        float sinTheta = sqrt(Xi.x);
        float phi = 2.0 * PI * Xi.y;

        vec3 dir = vec3(sinTheta * cos(phi), cosTheta, sinTheta * sin(phi));
        illuminance += skyRadiance(dir, sunDirection, sunIlluminance, mieG, 8);
    }

    FragColor = vec4(PI * illuminance / float(SAMPLE_COUNT), 1.0);
}
