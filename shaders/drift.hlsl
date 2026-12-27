// Small things that come off an armour and stay behind: embers that curl away, feathers that swing down.
//
//   user0: how far out its two places are to the left and the right of the effect, in metres (0: there is only one), how strong it curls (m/s2)
//          and how finely (1/m), how much of the wind takes it (m/s2)
//   user1: how strong it swings from side to side (m/s2; 0 is an ember, which glimmers instead), how fast (radians a second),
//          how wide its picture is for its height, how small the smallest is (1: all alike)
#include "kiln_hooks.hlsl"

// Numbers that stay the particle's own, out of the one it keeps (as in embers.hlsl).
float4 own(KilnSprite s)
{
    uint4 h = asuint(s.aux) + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}

float swing(KilnSprite s, float4 r, KilnContext c) { return s.age * c.user1.y * (0.8f + 0.4f * r.y) + 6.2831853f * r.z; }

void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s);
    float side = kiln_random(s) < 0.5f ? -1.0f : 1.0f;
    s.position += kiln_rotate(c.rotation, float3(side * c.user0.x, 0.0f, 0.0f)) * c.scale;
}

void drift(inout KilnSprite s, KilnContext c)
{
    float4 r = own(s);
    float3 push = kiln_curl(s.position * c.user0.z, s.age) * c.user0.y + c.wind * c.user0.w;
    if (c.user1.x > 0.0f)
        push += float3(cos(6.2831853f * r.x), 0.0f, sin(6.2831853f * r.x)) * (cos(swing(s, r, c)) * c.user1.x);
    s.velocity += push * c.dt;
}

void look(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float4 r = own(s);
    l.scale *= lerp(c.user1.w, 1.0f, r.w);
    l.scale.x *= c.user1.z;
    if (c.user1.x > 0.0f) {     // it turns over as it swings, and shows its edge now and then
        float at = swing(s, r, c);
        l.scale.x *= 0.30f + 0.70f * abs(cos(at * 0.5f));
        l.roll += 0.45f * sin(at);
    } else
        l.color *= 0.74f + 0.26f * sin(s.age * (8.0f + 12.0f * r.x) + 6.2831853f * r.y);
}

#define KILN_SPAWN begin
#define KILN_UPDATE drift
#define KILN_DRAW look
#include "kiln_hooks_main.hlsl"
