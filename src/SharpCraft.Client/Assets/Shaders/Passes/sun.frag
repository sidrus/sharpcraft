#version 450 core
out vec4 FragColor;

in vec2 TexCoord;
in vec3 WorldDir;

uniform vec3 sunColor;
uniform float sunLuminance;
uniform float sunElevation;   // sin(elevation); warmer near the horizon
uniform float elevationFade;  // 0 below horizon -> 1 once risen

void main() {
    // Clip the disc at the horizon so it's occluded by the ground/sea instead of floating below it
    // (gives a natural half-sun at sunrise/sunset). A tiny softening avoids a hard aliased cut.
    float horizon = smoothstep(-0.004, 0.004, normalize(WorldDir).y);
    if (horizon <= 0.0) discard;

    float dist = length(TexCoord - vec2(0.5));
    if (dist > 0.5) discard;

    // Soft edge for the sun
    float alpha = smoothstep(0.5, 0.49, dist) * elevationFade * horizon;

    vec3 tint = mix(vec3(1.0, 0.5, 0.25), sunColor, smoothstep(0.0, 0.25, sunElevation));

    FragColor = vec4(tint * sunLuminance, alpha);
}
