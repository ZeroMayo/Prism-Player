#ifndef RIPPLE_FS
#define RIPPLE_FS

#undef HIGH_PRECISION_VERTEX
#define HIGH_PRECISION_VERTEX

#include "sh_Utils.h"
#include "sh_Masking.h"

layout(location = 2) in highp vec2 v_TexCoord;

layout(std140, set = 0, binding = 0) uniform m_RippleParameters
{
    highp vec4 g_Geometry;
    highp vec4 g_MaskGeometry;
    highp vec4 g_MaskTransform;
    highp vec4 g_Corners;
    highp vec4 g_Shape;
};

layout(location = 0) out vec4 o_Colour;

highp float maskDistance(highp vec2 p, highp vec2 size, highp float radius, highp float exponent)
{
    radius = clamp(radius, 0.0, min(size.x, size.y) * 0.5);
    highp vec2 q = max(-p, p - size) + vec2(radius);
    highp float d = max(q.x, q.y);
    if (d > 0.0)
    {
        q = max(q, vec2(0.0));
        d = pow(pow(q.x, exponent) + pow(q.y, exponent), 1.0 / exponent);
    }
    return d - radius;
}

highp float coverage(highp float distance)
{
    highp float width = max(fwidth(distance) * 0.5, 3.0);
    return 1.0 - smoothstep(-width, width, distance);
}

void main(void)
{
    highp vec2 position = v_TexCoord * g_Geometry.xy;
    highp float ripple = coverage(length(position - g_Geometry.zw) - g_Shape.x);

    highp mat2 transform = mat2(g_MaskTransform.xy, g_MaskTransform.zw);
    highp vec2 maskPosition = transform * position + g_MaskGeometry.zw;
    bool right = maskPosition.x > g_MaskGeometry.x * 0.5;
    bool bottom = maskPosition.y > g_MaskGeometry.y * 0.5;
    highp float radius = bottom
        ? (right ? g_Corners.w : g_Corners.z)
        : (right ? g_Corners.y : g_Corners.x);
    highp float maskDist = maskDistance(maskPosition, g_MaskGeometry.xy, radius, g_Shape.y);
    // Feather inward so the corners stay soft without bleeding outside the control.
    highp float feather = max(0.0001, min(6.0, min(g_MaskGeometry.x, g_MaskGeometry.y) * 0.2));
    highp float mask = 1.0 - smoothstep(-feather, 0.0, maskDist);

    // Respect the active framework mask without drawing its border over the ripple.
    highp float outerMask = 1.0;
    if (g_IsMasking)
    {
        highp float outerRadius = getCornerRadius();
        highp float distance = distanceFromRoundedRect(vec2(0.0), outerRadius) - outerRadius;
        highp float blend = max(g_MaskingBlendRange, 0.0001);
        outerMask = 1.0 - smoothstep(-blend, blend, distance);
    }

    o_Colour = v_Colour * (ripple * mask * outerMask);
}

#endif
