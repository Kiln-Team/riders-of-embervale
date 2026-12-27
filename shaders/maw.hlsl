// What a dragon draws in before her fire comes, and what glows in her jaws.
//
// The effect stands deep in her open mouth, where the fire begins, and its up is the way the fire goes. The mod moves and turns it at every step
// (src/Dragon/Show/DragonBreaths.cs) and says how far she is:
//   number0  0 to 1 while she draws breath, 1 as long as she burns; -1 from the moment it bursts out, -2 when her breath was broken off
//   number1  metres from her mouth down to the ground, 0 where there is none near
//
// All metres below are those of a dragon in full size: the effect's scale makes them hers.
//
//   user0.x  0 drawn in, 1 drawn in off the ground, 2 stays in the jaws, 3 licks out between the teeth
//   user0.y  drawn in: from how many metres. In the jaws: so many metres ahead of the place
//   user0.z  drawn in: how wide the cone it comes from (radians, from its middle)
//   user0.w  drawn in: metres per second at her teeth
//   user1.x  drawn in: how much it turns round the way in
//   user1.y  drawn in: what is left of its size at her teeth
#include "kiln_hooks.hlsl"

static const float Teeth = 0.45f;   // metres from the place within which it is gone
static const float Low = 7.0f;      // a mouth higher than this over the ground draws nothing off it

float4 own(KilnSprite s)            // as in embers.hlsl: four numbers that stay the particle's own
{
    uint4 h = asuint(s.aux) + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}

float3 ahead(KilnContext c) { return kiln_rotate(c.rotation, float3(0.0f, 1.0f, 0.0f)); }

void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s);
    float4 r = own(s);
    float far = c.numbers0.x, kind = c.user0.x;
    if (kind > 1.5f && kind < 2.5f) return;
    if (far <= 0.0f || r.w > (kind > 2.5f ? far * far : 0.25f + 0.75f * far)) { s.alive = false; return; }     // the longer she draws, the more there is
    float3 way = ahead(c);
    float3 side = normalize(cross(way, abs(way.y) < 0.95f ? float3(0.0f, 1.0f, 0.0f) : float3(1.0f, 0.0f, 0.0f)));
    float3 over = cross(side, way);
    float turn = 6.2831853f * r.y;
    float down = c.numbers0.y;
    if (kind > 2.5f) {
        s.position = c.origin + (way * lerp(0.1f, 0.9f, r.x) + (side * cos(turn) + over * sin(turn)) * 0.28f) * c.scale;
        return;
    }
    if (kind > 0.5f) {
        if (down <= 0.0f || down > Low * c.scale) { s.alive = false; return; }
        float2 on = normalize(way.xz + float2(0.0001f, 0.0f));
        float a = (r.y - 0.5f) * 2.0f * c.user0.z;
        on = float2(on.x * cos(a) - on.y * sin(a), on.x * sin(a) + on.y * cos(a));
        float2 at = on * c.user0.y * c.scale * lerp(0.12f, 1.0f, sqrt(r.x));
        s.position = float3(c.origin.x + at.x, c.origin.y - down + 0.15f, c.origin.z + at.y);
    }
    else {
        float open = c.user0.z * sqrt(r.z);
        s.position = c.origin + (way * cos(open) + (side * cos(turn) + over * sin(turn)) * sin(open)) * c.user0.y * c.scale * lerp(0.4f, 1.0f, r.x);
        if (down > 0.0f) s.position.y = max(s.position.y, c.origin.y - down + 0.1f);
    }
    s.velocity = float3(0.0f, 0.05f, 0.0f);
}

void flow(inout KilnSprite s, KilnContext c)
{
    float far = c.numbers0.x, kind = c.user0.x;
    float3 way = ahead(c);
    if (kind > 2.5f) {                      // a lick of flame: off her teeth and up
        s.velocity += float3(0.0f, 4.5f, 0.0f) * c.scale * c.dt;
        return;
    }
    if (kind > 1.5f) {
        s.position = c.origin + way * c.user0.y * c.scale;
        s.velocity = float3(0.0f, 0.0f, 0.0f);
        return;
    }
    if (far < -1.5f) {                      // broken off: what was on its way sinks
        s.velocity = lerp(s.velocity, (float3(0.0f, -0.8f, 0.0f) + kiln_curl(s.position / c.scale, s.age) * 0.8f) * c.scale, saturate(c.dt * 5.0f));
        s.age += c.dt;
        return;
    }
    if (far < -0.5f) {                      // it bursts out: the fire takes along what is in its way
        float4 r = own(s);
        float3 aside = kiln_curl(s.position / c.scale * 0.9f, r.x * 9.0f) * 7.0f;
        s.velocity = lerp(s.velocity, (way * lerp(9.0f, 26.0f, r.y) + aside) * c.scale, saturate(c.dt * lerp(5.0f, 14.0f, r.z)));
        s.age += c.dt * 3.0f;
        return;
    }
    float3 to = c.origin - s.position;
    float gap = length(to);
    to /= max(gap, 0.001f);
    if (gap < Teeth * c.scale || (gap < 2.5f * c.scale && dot(to, way) > 0.35f)) { s.alive = false; return; }      // between her teeth, or past them
    float near = 1.0f - saturate(gap / (c.user0.y * c.scale));
    float pull = c.user0.w * (0.22f + 0.78f * near * near) * (0.55f + 0.45f * far) * saturate(0.1f + s.age * 3.0f);
    float3 round = cross(way, to);
    s.velocity = (to * pull + (round * c.user1.x * pull + kiln_curl(s.position / c.scale * 0.7f, s.age) * 0.9f) * (1.0f - near)) * c.scale;
}

void glow(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float4 r = own(s);
    float far = c.numbers0.x, kind = c.user0.x;
    if (kind > 1.5f && kind < 2.5f) {
        far = saturate(far);
        float flicker = 0.86f + 0.14f * kiln_noise(float3(s.age * 11.0f, r.x * 40.0f, 0.0f));
        l.scale *= lerp(0.35f, 1.0f, far) * flicker;
        l.alpha *= far;
        l.color *= (0.45f + 0.55f * far) * flicker;
        if (far <= 0.0f) l.visible = false;
        return;
    }
    l.scale *= 0.6f + 0.8f * r.z;
    if (kind > 2.5f) return;
    float near = 1.0f - saturate(length(c.origin - s.position) / (c.user0.y * c.scale));
    l.scale *= lerp(1.0f, c.user1.y, near * near);
    l.alpha *= saturate(s.age * 6.0f);
    l.color *= lerp(1.0f, 1.9f, near * near);       // brighter where the glow of her throat is
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW glow
#include "kiln_hooks_main.hlsl"
