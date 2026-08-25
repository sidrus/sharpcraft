#version 460 core
out vec4 FragColor;

in vec3 WorldDir;

#include "../Common/atmosphere.glsl"

uniform vec3 sunDirection;
uniform vec3 sunIlluminance;
uniform float mieG;

void main() {
    FragColor = vec4(skyRadiance(normalize(WorldDir), sunDirection, sunIlluminance, mieG, 16), 1.0);
}
