// What the two shaders of her rage share (rage.hlsl on her, scorch.hlsl round her): the clock of her charge, numbers of a particle's own, the colours of heat.
#include "kiln_hooks.hlsl"

static const float Tau = 6.2831853f;
// Seconds of her charge: the glow begins, the ground breaks, she roars, her hands strike the ground again; from there she winds herself up in three pulls, holds her breath and springs.
static const float Begins = 2.5f, Reddens = 6.0f, Roars = 6.66f, Falls = 8.98f, Second = 10.5f, Third = 12.0f, Holds = 13.75f, Springs = 14.0f;

float4 mixes(uint seed)
{
    uint4 h = seed + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}
float4 own(KilnSprite s) { return mixes(asuint(s.aux)); }
uint what(KilnContext c) { return (uint)(c.user0.x + 0.5f); }
float soft(float a, float b, float x) { x = saturate((x - a) / (b - a)); return x * x * (3.0f - 2.0f * x); }
float2 round_(float a) { return float2(sin(a), cos(a)); }
float deep(float at) { return 0.30f * soft(Falls, Falls + 0.9f, at) + 0.35f * soft(Second, Second + 0.9f, at) + 0.35f * soft(Third, Third + 1.2f, at); }          // how far she is wound up
float pulls(float at)                                          // how hard everything is drawn to her: three pulls, each stronger, nothing while she holds her breath
{
    return 0.55f * soft(Falls, Falls + 0.3f, at) * (1.0f - 0.7f * soft(Falls + 0.8f, Falls + 1.4f, at)) * (1.0f - soft(Holds - 0.5f, Holds - 0.1f, at))
         + 0.60f * soft(Second, Second + 0.3f, at) * (1.0f - 0.7f * soft(Second + 0.8f, Second + 1.4f, at)) * (1.0f - soft(Holds - 0.5f, Holds - 0.1f, at)) + 0.75f * soft(Third, Third + 0.3f, at) * (1.0f - soft(Holds - 0.5f, Holds - 0.1f, at));
}
float beats(float at)                                          // her heart as the music has it: each full second, from Falls on each half second, a weaker one after each; steady while she holds her breath
{
    if (at < 0.0f || at > Holds - 0.2f) return 0.55f;
    float quick = at > 8.9f ? 1.0f : 0.0f, p = quick > 0.5f ? 0.5f * frac(2.0f * at) : frac(at), e = p - (quick > 0.5f ? 0.17f : 0.25f);
    return soft(0.0f, 0.03f, p) * exp(-p / 0.15f) + (e > 0.0f ? 0.55f * soft(0.0f, 0.03f, e) * exp(-e / 0.15f) : 0.0f);
}

// Dark red, red, orange, yellow, nearly white: as in dive.hlsl.
float3 heat(float q)
{
    q = saturate(q) * 4.0f;
    float3 a = float3(0.30f, 0.022f, 0.006f), b = float3(0.95f, 0.13f, 0.022f), d = float3(1.35f, 0.42f, 0.07f), e = float3(1.6f, 0.92f, 0.32f), f = float3(1.9f, 1.55f, 1.05f);
    return q < 1.0f ? lerp(a, b, q) : q < 2.0f ? lerp(b, d, q - 1.0f) : q < 3.0f ? lerp(d, e, q - 2.0f) : lerp(e, f, q - 3.0f);
}
float3 ahead(KilnContext c) { float3 z = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f)); z.y = 0.0f; return z / max(length(z), 0.01f); }
