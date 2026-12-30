layout(std140, set = 0, binding = 0) uniform m_RetroGameParameters
{
    highp vec2 g_TexSize;
    highp float g_Strength;
    highp float g_PixelSize;
};

layout(set = 1, binding = 0) uniform highp texture2D m_Texture;
layout(set = 1, binding = 1) uniform highp sampler m_Sampler;
layout(location = 0) out vec4 o_Colour;

// A 4 by 4 Bayer matrix, evaluated without dynamic array indexing.
highp float bayer2(highp vec2 p)
{
    return mod(2.0 * p.x + 3.0 * p.y, 4.0);
}

void main(void)
{
    highp vec2 uv = gl_FragCoord.xy / g_TexSize;
    highp vec4 source = texture(sampler2D(m_Texture, m_Sampler), uv);
    highp float size = max(g_PixelSize, 1.0);
    highp vec2 cell = floor(gl_FragCoord.xy / size);
    highp vec2 sampleUv = min((cell + 0.5) * size, g_TexSize - 0.5) / g_TexSize;
    highp vec4 pixel = texture(sampler2D(m_Texture, m_Sampler), sampleUv);

    // Combine two 2 by 2 patterns into a 4 by 4 ordered threshold.
    highp float threshold = (4.0 * bayer2(mod(cell, 2.0)) + bayer2(mod(floor(cell / 2.0), 2.0)) + 0.5) / 16.0;
    highp vec3 levels = vec3(31.0, 63.0, 31.0);
    highp vec3 colour = clamp(floor(clamp(pixel.rgb, 0.0, 1.0) * levels + threshold) / levels, 0.0, 1.0);
    o_Colour = mix(source, vec4(colour, pixel.a), clamp(g_Strength, 0.0, 1.0));
}
