#version 450 core

out float FragColor;
in vec2 TexCoords;

uniform sampler2D hdrTexture;
uniform vec2 sourceTexelSize;

float luminance(vec3 c)
{
    return dot(c, vec3(0.2126, 0.7152, 0.0722));
}

float logLuminance(vec2 uv)
{
    return log2(max(luminance(texture(hdrTexture, uv).rgb), 1e-4));
}

void main()
{
    vec2 o = sourceTexelSize * 0.5;
    FragColor = 0.25 * (logLuminance(TexCoords + vec2(-o.x, -o.y))
                      + logLuminance(TexCoords + vec2( o.x, -o.y))
                      + logLuminance(TexCoords + vec2(-o.x,  o.y))
                      + logLuminance(TexCoords + vec2( o.x,  o.y)));
}
