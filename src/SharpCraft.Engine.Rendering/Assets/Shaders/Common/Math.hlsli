#pragma once

static const float PI = 3.14159265359;
static const float TWO_PI = 6.28318530718;
static const float INV_PI = 0.31830988618;
static const float HalfPrecisionSceneCeiling = 32752.0;

float CalculateInterleavedGradientNoise(float2 position)
{
    return frac(52.9829189 * frac(dot(position, float2(0.06711056, 0.00583715))));
}
