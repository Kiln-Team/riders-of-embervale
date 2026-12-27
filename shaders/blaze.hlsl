// Fire on the ground: a bed of flames that stands on burnt earth, its coals and its sparks (blocks/dragon.vfx.json; the pictures: art/dragon/fx/groundfire/).
//
// A flame is a wide, low picture that stands upright, turned to the player, its foot in the ground; on a slope it leans with it, and before one who looks down on it
// it lies back, or it would be a line from the saddle of a dragon. The sheet holds several fires one after the other; every flame plays one of them, from a moment
// of its own and at a speed of its own, so no two neighbours match.
//
//   number0        seconds that it burns, 0: what the block says. When they are over no flame stands any more: flames hurt, coals don't
//   number1..7     how much higher the ground lies than the effect, in metres, at seven spots round it, as far out as user0.z. 0: along the effect's own up
//
//   user0.x  what it is: 0 flames, 1 coals (lie flat), 2 sparks
//   user0.y  where: 0 all over a disc, 1 on its rim, 2 where it was born (a block with a rate: a trail), 3 in three clumps of a disc, one tall, one half as tall, one low, with gaps between them
//   user0.z  how far out, metres      user0.w  how many of them
//   user1.x  flames, coals: how wide, metres; sparks: how high they fly      user1.y  seconds      user1.z  flames: pictures in one fire; coals: seconds they glow on; sparks: seconds of one flight
//   user1.w  flames: which fires of the sheet: ten times the first (0, 1, 2) and how many; coals: how many pictures
#include "kiln_hooks.hlsl"

static const float Pi = 3.14159265f;
static const float Fps = 24.0f;             // the block's flipbook says the same
static const float High = 0.5f;             // of its width: the pictures are twice as wide as high

float4 mixes(uint seed)                     // four numbers out of one, 0 to 1
{
    uint4 h = seed + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}
float4 own(KilnSprite s) { return mixes(asuint(s.aux)); }          // four that stay the particle's own
float4 more(KilnSprite s) { return mixes(asuint(s.aux) + 7919u); }
uint what(KilnContext c) { return (uint)(c.user0.x + 0.5f); }
uint where(KilnContext c) { return (uint)(c.user0.y + 0.5f); }
float time(KilnSprite s) { return s.roll; }                        // Kiln adds spin x seconds to it, and spin is 1. The age belongs to the picture
float born(KilnSprite s) { return s.life - 8192.0f; }                // and the life, longer than any age, remembers how high the ground was where it was born
float burns(KilnContext c, float4 r)                               // how long: a place as long as it is told; what lies on a trail, each its own time
{
    float all = c.numbers0.x > 0.01f ? c.numbers0.x : c.user1.y;
    return where(c) == 2u ? all * (0.8f + 0.2f * r.w) : all;
}

// ---- where
float3 slope(KilnContext c) { return kiln_rotate(c.rotation, float3(0.0f, 1.0f, 0.0f)); }
float spot(KilnContext c, uint i) { return i < 3u ? (i == 0u ? c.numbers0.y : i == 1u ? c.numbers0.z : c.numbers0.w) : (i == 3u ? c.numbers1.x : i == 4u ? c.numbers1.y : i == 5u ? c.numbers1.z : c.numbers1.w); }
float rises(KilnContext c, float2 to)                              // how much higher the ground is there, metres from the middle
{
    float3 n = slope(c);
    float lies = n.y > 0.3f ? -dot(to, n.xz) / n.y : 0.0f, far = length(to) / max(c.user0.z * c.scale, 0.01f);
    float3 z = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f));
    float x = frac((atan2(to.x, to.y) - atan2(z.x, z.z)) / (2.0f * Pi) + 2.0f) * 7.0f;
    uint i = (uint)x % 7u;
    return lies + lerp(spot(c, i), spot(c, (i + 1u) % 7u), frac(x)) * min(far, 1.2f);
}
float3 clump(KilnContext c, uint i)                                // x z of its middle, of the radius; and how tall its flames are, of the tallest
{
    uint own_ = asuint(c.origin.x) * 31u + asuint(c.origin.z), k = i % 6u; k = k == 3u ? 2u : k == 1u || k == 4u ? 1u : 0u;
    float4 a = mixes(own_), h = mixes(own_ + 613u * (k + 1u));
    float turn = 2.0f * Pi * a.x + ((float)k + 0.5f * (h.x - 0.5f)) * 2.0943951f, far = (k == 0u ? 0.12f : k == 1u ? 0.46f : 0.60f) + 0.16f * h.y;
    return float3(sin(turn) * far, cos(turn) * far, (k == 0u ? 0.92f : k == 1u ? 0.56f : 0.36f) + 0.16f * h.z);
}
float patchy(float2 p)                                             // 0 to 1 over the ground, a hill every three metres or so: along a trail the flames stand in clumps too
{
    p /= 2.6f; float2 i = floor(p), f = p - i; f = f * f * (3.0f - 2.0f * f);
    float4 h = float4(mixes(asuint(i.x) * 31u + asuint(i.y)).x, mixes(asuint(i.x + 1.0f) * 31u + asuint(i.y)).x, mixes(asuint(i.x) * 31u + asuint(i.y + 1.0f)).x, mixes(asuint(i.x + 1.0f) * 31u + asuint(i.y + 1.0f)).x);
    return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
}
float tall(KilnContext c, float4 q, float2 at)                     // of the tallest: most are low, a few stand high
{
    if (where(c) == 3u) return clump(c, c.index).z * (0.86f + 0.28f * q.x);
    float own_ = 0.42f + 0.62f * q.x * q.x;
    if (where(c) == 2u && c.user1.w < 2.5f) own_ = 0.55f + 0.5f * q.x;                  // a trail's tall ones
    return where(c) == 2u ? own_ * (0.55f + 0.75f * smoothstep(0.35f, 0.75f, patchy(at))) : own_;
}
float2 stands(KilnContext c, float4 r)                             // of a place's many
{
    if (where(c) == 3u) { float b = 2.0f * Pi * r.x; return (clump(c, c.index).xy + float2(sin(b), cos(b)) * 0.24f * sqrt(r.y)) * c.user0.z * c.scale; }
    float many = max(c.user0.w, 1.0f), i = (float)c.index, turn = asuint(c.origin.x) % 628u * 0.01f;
    float a = where(c) == 1u ? 2.0f * Pi * (i + 0.7f * r.x) / many + turn : i * 2.399963f + 0.8f * r.x + turn;
    float far = c.user0.z * c.scale * (where(c) == 1u ? 0.86f + 0.14f * r.y : sqrt((i + 0.15f + 0.5f * r.y) / many));
    return float2(sin(a), cos(a)) * far;
}

// ---- a flame's life: it catches from below, stands, sinks into its coals in the last second and is gone when the time is over
float stood(KilnContext c, float4 r, float t)
{
    float all = burns(c, r), late = where(c) == 2u ? 1.4f : 0.9f + 0.5f * r.z;
    return smoothstep(0.0f, 0.35f + 0.55f * r.y, t) * (1.0f - smoothstep(all - late, all, t));
}
float2 wide(KilnContext c, float4 r, float4 q, float t, float2 at)  // its width and height, metres
{
    float up = stood(c, r, t), high = tall(c, q, at), w = c.user1.x * c.scale * (0.85f + 0.3f * r.x) * lerp(0.62f, 1.0f, saturate(high));
    return float2(w * (0.72f + 0.28f * up), w * High * lerp(0.74f, 1.2f, saturate(high)) * (0.86f + 0.36f * q.y * q.y) * (0.16f + 0.84f * up));
}
float3 faces(KilnContext c, float3 at, out float3 up)              // where a flame turns its picture, and where the picture's top then points
{
    float3 v = c.cameraPosition - at; float flat = length(v.xz); float2 h = flat > 0.001f ? v.xz / flat : float2(0.0f, 1.0f);
    float back = min(0.72f * max(atan2(v.y, max(flat, 0.001f)) - 0.14f, 0.0f), 1.0f);   // from the ground: upright. From 45 degrees over it: laid back by 26
    up = float3(-h.x * sin(back), cos(back), -h.y * sin(back));
    return float3(h.x * cos(back), sin(back), h.y * cos(back));
}

void blaze_spawn(inout KilnSprite s, KilnContext c)
{
    s.aux = asfloat(0x3f800000u | (uint)(kiln_random(s) * 8388607.0f));
    s.roll = 0.0f; s.spin = 1.0f; s.life = 8192.0f + s.position.y; s.velocity = float3(0.0f, 0.0f, 0.0f);
}

void blaze_update(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    float4 r = own(s), q = more(s);
    float t = time(s), all = burns(c, r);
    if (t > all + (kind == 1u ? c.user1.z : kind == 2u ? 1.0f : 0.0f)) { s.alive = false; return; }
    float2 to = where(c) == 2u ? s.position.xz - c.origin.xz : stands(c, r);
    if (kind == 2u) {
        float x = t / (c.user1.z * (0.7f + 0.6f * r.z)) + r.w, turn = frac(x);
        float4 h = mixes((uint)x * 97u + c.index * 7919u + asuint(c.origin.x));
        float a = 2.0f * Pi * h.x, far = c.user0.z * c.scale * sqrt(h.y), y = c.user1.x * turn * (0.4f + 0.8f * h.z);
        float3 p = float3(sin(a) * far, 0.0f, cos(a) * far);
        s.age = turn * s.life;                                     // the block's curves run once in every flight
        p.xz += float2(sin(y * 3.1f + h.w * 6.3f), cos(y * 2.3f + h.x * 6.3f)) * 0.22f * y + c.wind.xz * 0.06f * y;
        s.position = c.origin + p + float3(0.0f, rises(c, p.xz) + 0.1f + y, 0.0f);
        return;
    }
    if (where(c) != 2u) s.position = c.origin + float3(to.x, 0.0f, to.y);
    if (kind == 1u) { s.age = (min(floor(q.y * max(c.user1.w, 1.0f)), max(c.user1.w, 1.0f) - 1.0f) + 0.5f) / Fps; if (where(c) != 2u) s.position.y = c.origin.y + rises(c, to) + 0.05f + 0.02f * r.z; return; }
    // the picture
    float each = max(c.user1.z, 1.0f), from = floor(c.user1.w / 10.0f + 0.01f), fires = max(c.user1.w - 10.0f * from, 1.0f), first = from + min(floor(q.y * fires), fires - 1.0f);
    s.age = (first * each + min(fmod(q.z * each + t * Fps * (0.88f + 0.24f * q.w), each), each - 0.01f)) / Fps;
    // turned to the player; it stands a hand's breadth in the ground
    float3 foot = float3(c.origin.x + to.x, where(c) == 2u ? born(s) : c.origin.y + rises(c, to), c.origin.z + to.y), up;
    float was = length(s.velocity);
    if (where(c) == 2u && was > 0.0f) {                            // how far the picture's middle was moved off its foot stands in the velocity: a trail's flame knows its foot by that
        float3 n = s.velocity / was;
        foot.xz += normalize(n.xz) * n.y * was * 10000.0f;
    }
    float3 way = faces(c, foot, up); float half_ = 0.45f * wide(c, r, q, t, foot.xz).y;
    s.velocity = way * max(half_, 0.001f) * 0.0001f;
    s.position = foot + up * half_;
}

void blaze_draw(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    float4 r = own(s), q = more(s);
    float t = time(s), all = burns(c, r);
    if (kind == 2u) {
        l.roll = 6.28f * r.x; l.scale *= 0.6f + 0.8f * r.y;
        l.alpha *= saturate(t * 2.0f) * (1.0f - smoothstep(all - 0.4f, all + 1.0f, t));
        return;
    }
    if (kind == 1u) {
        float cold = 0.6f * smoothstep(all - 1.2f, all + 1.0f, t) + 0.4f * saturate((t - all) / max(0.8f * c.user1.z, 0.01f)), pulse = 0.86f + 0.14f * sin(t * (1.3f + 1.9f * r.x) + 6.0f * r.w);
        l.color *= lerp(float3(1.0f, 1.0f, 1.0f), float3(0.16f, 0.022f, 0.008f), cold) * pulse;
        l.alpha *= smoothstep(0.0f, 0.5f, t) * (1.0f - smoothstep(all + 0.35f * c.user1.z, all + c.user1.z, t));
        l.scale = c.user1.x * c.scale * (0.85f + 0.3f * r.y); l.roll = 6.28f * r.x;
        return;
    }
    float up = stood(c, r, t);
    float2 size = wide(c, r, q, t, where(c) == 2u ? s.position.xz : c.origin.xz);
    float3 view = normalize(c.cameraPosition - s.position + float3(0.0f, 0.0f, 0.0001f)), n = slope(c), side = normalize(float3(view.z, 0.0f, -view.x) + float3(0.0001f, 0.0f, 0.0f));
    l.scale = float3(size, 1.0f);
    l.roll = n.y > 0.3f ? clamp(atan(dot(side, n) / n.y), -0.5f, 0.5f) : 0.0f;
    l.color *= lerp(float3(0.8f, 0.42f, 0.3f), float3(1.0f, 1.0f, 1.0f), up) * (0.9f + 0.2f * r.w);
    l.alpha *= smoothstep(0.02f, 0.3f, up);
}

#define KILN_SPAWN blaze_spawn
#define KILN_UPDATE blaze_update
#define KILN_DRAW blaze_draw
#include "kiln_hooks_main.hlsl"
