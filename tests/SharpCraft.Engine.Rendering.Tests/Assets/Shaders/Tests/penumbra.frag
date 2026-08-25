#version 460 core
out vec4 FragColor;

in vec2 TexCoords;

#include "../Common/shadows.glsl"

uniform float depthDelta;
uniform float depthRange;
uniform float penumbraScale;
uniform float texelSize;

void main() {
    FragColor = vec4(PenumbraRadiusTexels(depthDelta, depthRange, penumbraScale, texelSize), 0.0, 0.0, 1.0);
}
