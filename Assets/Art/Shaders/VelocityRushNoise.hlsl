#ifndef VELOCITY_RUSH_NOISE_INCLUDED
#define VELOCITY_RUSH_NOISE_INCLUDED

// Small, dependency-free gradient Perlin noise helpers shared by the custom shaders.
// VR_PerlinNoise* returns approximately [-1, 1]; the *01 variants return [0, 1].

float2 VR_Gradient2D(float2 p)
{
    float angle = frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123) * 6.28318530718;
    return float2(cos(angle), sin(angle));
}

float VR_PerlinNoise2D(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

    float n00 = dot(VR_Gradient2D(i + float2(0.0, 0.0)), f - float2(0.0, 0.0));
    float n10 = dot(VR_Gradient2D(i + float2(1.0, 0.0)), f - float2(1.0, 0.0));
    float n01 = dot(VR_Gradient2D(i + float2(0.0, 1.0)), f - float2(0.0, 1.0));
    float n11 = dot(VR_Gradient2D(i + float2(1.0, 1.0)), f - float2(1.0, 1.0));

    return lerp(lerp(n00, n10, u.x), lerp(n01, n11, u.x), u.y);
}

float VR_Perlin01_2D(float2 p)
{
    return saturate(VR_PerlinNoise2D(p) * 0.5 + 0.5);
}

float VR_Fbm2D(float2 p)
{
    float value = 0.0;
    float amplitude = 0.5;
    for (int octave = 0; octave < 4; octave++)
    {
        value += VR_PerlinNoise2D(p) * amplitude;
        p = p * 2.03 + float2(17.1, 9.2);
        amplitude *= 0.5;
    }
    return value;
}

float VR_Fbm01_2D(float2 p)
{
    return saturate(VR_Fbm2D(p) * 0.5 + 0.5);
}

float3 VR_Gradient3D(float3 p)
{
    float3 hash = float3(
        dot(p, float3(127.1, 311.7, 74.7)),
        dot(p, float3(269.5, 183.3, 246.1)),
        dot(p, float3(113.5, 271.9, 124.6)));
    return normalize(frac(sin(hash) * 43758.5453123) * 2.0 - 1.0 + float3(0.0001, 0.0002, 0.0003));
}

float VR_PerlinNoise3D(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    float3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

    float n000 = dot(VR_Gradient3D(i + float3(0.0, 0.0, 0.0)), f - float3(0.0, 0.0, 0.0));
    float n100 = dot(VR_Gradient3D(i + float3(1.0, 0.0, 0.0)), f - float3(1.0, 0.0, 0.0));
    float n010 = dot(VR_Gradient3D(i + float3(0.0, 1.0, 0.0)), f - float3(0.0, 1.0, 0.0));
    float n110 = dot(VR_Gradient3D(i + float3(1.0, 1.0, 0.0)), f - float3(1.0, 1.0, 0.0));
    float n001 = dot(VR_Gradient3D(i + float3(0.0, 0.0, 1.0)), f - float3(0.0, 0.0, 1.0));
    float n101 = dot(VR_Gradient3D(i + float3(1.0, 0.0, 1.0)), f - float3(1.0, 0.0, 1.0));
    float n011 = dot(VR_Gradient3D(i + float3(0.0, 1.0, 1.0)), f - float3(0.0, 1.0, 1.0));
    float n111 = dot(VR_Gradient3D(i + float3(1.0, 1.0, 1.0)), f - float3(1.0, 1.0, 1.0));

    float x00 = lerp(n000, n100, u.x);
    float x10 = lerp(n010, n110, u.x);
    float x01 = lerp(n001, n101, u.x);
    float x11 = lerp(n011, n111, u.x);
    return lerp(lerp(x00, x10, u.y), lerp(x01, x11, u.y), u.z);
}

#endif
