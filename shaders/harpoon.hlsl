// The harpoons of the Dragon Trap (blocks/harpoon.vfx.json, written by art/harpoon/looks.py): what flies when a bolt leaves, strikes, its chain snaps tight, glows, and bursts in molten iron.
//
// Most of it lies along a line, the chain's: it begins at the effect, goes the effect's own way ahead (z), and is so long:
//   number0   metres of the line
//   number1   seconds it goes on for, where it has a time of its own (the drum turns, the chain glows until it bursts); for the bolt: metres a second
//   number2   for the bolt: metres a second it falls faster with each second
//   number6   how far the ground lies below the other end of the line, number7: below the effect, metres. 0: nobody has said; what falls then falls until it is gone
//
// Everything's way is worked out anew for each moment from its place in the block, never step by step: so a drop's tail is the same drop a little earlier, and the light it leaves on the ground lies where it falls.
//
//   user0.x  what it is               user0.y                 user0.z                user0.w                user1.x             user1.y            user1.z              user1.w
//    1 a molten drop and its tail     drops + pieces/100      a piece is so late     thrown aside, m/s      thrown up, m/s      falls, m/s2        how thick, m         runs along the line in, s; below 0: they drip as it glows
//    2 the light round its head       the same                the same               the same               the same            the same           how large, m         the same
//    3 what it leaves on the ground   the same                -                      the same               the same            the same           how large, m         the same
//    4 the flash along the line       pieces                  -                      -                      -                   -                  how thick, m         runs along the line in, s
//    5 sparks out of the line         only so far along it, m slows down             fastest, m/s           falls, m/s2         how hot            how thick, m         runs along the line in, s
//    6 dust shaken off it             pieces                  slows down             fastest aside, m/s     sinks, m/s          as wide at birth   and later, m         runs along the line in, s
//    7 dust off the ground under it   pieces                  slows down             fastest, m/s           rises, m/s          from below so high as wide, m           runs along the line in, s
//    8 crumbs shaken off it           only so far along it, m -                      fastest, m/s           falls, m/s2         -                  how thick, m         runs along the line in, s
//    9 what the bolt leaves behind    pieces                  -                      -                      -                   -                  how thick, m         -
//   10 out of the place, a fan        opens by, radians       slows down             fastest, m/s           falls, m/s2         how hot; 0: dark   how thick, m         1: back along the line, against the bolt; -1: with it
//   11 sparks off the drum            opens by, radians       slows down             fastest, m/s           falls, m/s2         how hot            how thick, m         metres round the drum they come from
//   12 embers that rise off the line  -                       -                      -                      rise, m/s           how hot            how thick, m         -
//   13 what sprays where it lands    drops + pieces/100      -                      the same               the same            the same           how thick, m         the same
#include "kiln_hooks.hlsl"

static const float Tau = 6.2831853f;
uint what(KilnContext c) { return (uint)(c.user0.x + 0.5f); }
uint many(KilnContext c) { return max((uint)(c.user0.y + 0.005f), 1u); }
uint pieces(KilnContext c) { return max((uint)(frac(c.user0.y + 0.005f) * 100.0f), 1u); }
float soft(float a, float b, float x) { x = saturate((x - a) / (b - a)); return x * x * (3.0f - 2.0f * x); }
float3 ahead(KilnContext c) { return kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f)); }
float metres(KilnContext c) { return c.numbers0.x > 0.05f ? c.numbers0.x : 12.0f; }

// Four numbers that belong to one thing of this one play: the same for all pieces of a drop, in all three of its layers.
float4 own(KilnContext c, uint which, uint set)
{
    uint seat = (uint)(int)floor(c.origin.x * 16.0f) * 73856093u ^ (uint)(int)floor(c.origin.z * 16.0f) * 19349663u;
    uint4 h = uint4(which * 4u, which * 4u + 1u, which * 4u + 2u, which * 4u + 3u) * 0x9e3779b9u + set * 0x3c6ef372u + seat;
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}

// Dark red, red, orange, yellow, nearly white: as in finish.hlsl.
float3 heat(float q)
{
    q = saturate(q) * 4.0f;
    float3 a = float3(0.30f, 0.022f, 0.006f), b = float3(0.95f, 0.13f, 0.022f), d = float3(1.35f, 0.42f, 0.07f), e = float3(1.6f, 0.92f, 0.32f), f = float3(1.9f, 1.55f, 1.05f);
    return q < 1.0f ? lerp(a, b, q) : q < 2.0f ? lerp(b, d, q - 1.0f) : q < 3.0f ? lerp(d, e, q - 2.0f) : lerp(e, f, q - 3.0f);
}

// The two ways across the line: one level, one up as far as the line lets it.
void across(KilnContext c, out float3 side, out float3 up)
{
    float3 z = ahead(c); side = float3(z.z, 0.0f, -z.x);
    side = dot(side, side) > 1e-4f ? normalize(side) : float3(1.0f, 0.0f, 0.0f); up = cross(z, side);
}
// How high the ground lies under a place. Far below if nobody has said.
float floor_(KilnContext c, float3 p)
{
    if (c.numbers1.w <= 0.0f && c.numbers1.z <= 0.0f) return c.origin.y - 1000.0f;
    float3 z = ahead(c); float2 way = z.xz * metres(c); float on = saturate(dot(p.xz - c.origin.xz, way) / max(dot(way, way), 0.01f));
    return lerp(c.origin.y - c.numbers1.w, c.origin.y + z.y * metres(c) - c.numbers1.z, on);
}

// ---- a molten drop: thrown, falls, hops once, lies there
struct Drop { float3 at; float3 goes; float waits; float falls; float lands; float3 hops; float rests; float4 r; };
Drop drop(KilnContext c, uint i)
{
    Drop d; float4 r = own(c, i, 1u), q = own(c, i, 2u); d.r = r; d.falls = max(c.user1.y, 1.0f);
    float on = ((float)i + r.x) / (float)many(c); float3 side, up; across(c, side, up); float3 z = ahead(c), sky = float3(0.0f, 1.0f, 0.0f);
    d.at = c.origin + z * on * metres(c);
    if (c.user1.w >= 0.0f) {
        // most are thrown a little aside, a few far
        float a = Tau * q.x, fast = c.user0.w * (0.12f + 0.88f * q.y * q.y * q.y);
        d.waits = c.user1.w * on + 0.07f * r.y; d.goes = (side * cos(a) + up * sin(a)) * fast + z * (q.z - 0.5f) * 3.0f + sky * c.user1.x * q.w;
    }
    else {                              // they gather on the hot iron and let go, more and more of them
        d.waits = max(c.numbers0.y, 0.5f) * (0.30f + 0.70f * sqrt(r.y)); d.goes = side * (q.x - 0.5f) * c.user0.w + sky * c.user1.x * (q.w - 0.5f);
    }
    float t = 0.0f, low = floor_(c, d.at);
    for (int k = 0; k < 3; k++) { t = (d.goes.y + sqrt(max(d.goes.y * d.goes.y + 2.0f * d.falls * max(d.at.y - low, 0.0f), 0.0f))) / d.falls; low = floor_(c, d.at + d.goes * min(t, 6.0f)); }
    d.lands = t; float down = d.falls * t - d.goes.y;
    d.hops = float3(d.goes.x * 0.35f, min(down * (0.10f + 0.18f * q.z), 2.6f), d.goes.z * 0.35f); d.rests = d.lands + 2.0f * d.hops.y / d.falls;
    return d;
}
float3 where_(Drop d, float t)
{
    t = max(t, 0.0f); float a = min(t, d.lands); float3 p = d.at + d.goes * a; p.y -= 0.5f * d.falls * a * a;
    if (t > d.lands) { float b = min(t, d.rests) - d.lands; p += d.hops * b; p.y -= 0.5f * d.falls * b * b; }
    return p;
}

// ---- thrown and slowed by the air: how far it has come, and how fast it still is
float3 thrown(float3 from, float3 goes, float slows, float falls, float t, out float3 now)
{
    float k = max(slows, 0.01f), e = exp(-k * t), g = falls / k; now = goes * e; now.y -= g * (1.0f - e);
    float3 p = from + goes * (1.0f - e) / k; p.y -= g * (t - (1.0f - e) / k); return p;
}
// It strikes the ground, hops low and lies.
void lands(KilnContext c, inout float3 p, inout float3 v)
{
    float low = floor_(c, p) + 0.02f;
    if (p.y < low) { float deep = low - p.y; p.y = low + min(deep * 0.12f, 0.18f) * saturate(1.0f - deep * 0.25f); v = float3(v.x, 0.0f, v.z) * 0.5f + float3(0.0f, 0.02f, 0.0f); }
}

void begin(inout KilnSprite s, KilnContext c) { s.velocity = 0.0f; s.position = c.origin; }

void flow(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c), i = c.index; float4 r = own(c, i, 3u), q = own(c, i, 4u); float3 z = ahead(c), sky = float3(0.0f, 1.0f, 0.0f), side, up; across(c, side, up);
    float long_ = metres(c), runs = max(c.user1.w, 0.0f);
    if (kind <= 3u) {
        uint each = kind == 1u ? pieces(c) : 1u; Drop d = drop(c, i / each); float t = s.age - d.waits; uint piece = i % each;
        if (kind == 3u) { s.position = where_(d, 1e3f); s.position.y = floor_(c, s.position) + 0.035f + 0.01f * d.r.z; s.velocity = 0.0f; return; }
        float late = max(c.user0.z, 0.01f); float3 a = where_(d, t - late * (float)piece), b = where_(d, t - late * (float)(piece + 1u));
        s.position = (a + b) * 0.5f; s.velocity = (a - b) / late; if (dot(s.velocity, s.velocity) < 1e-4f) s.velocity = sky * 0.01f;
    }
    else if (kind == 13u) {             // up and aside out of the place a drop strikes
        Drop d = drop(c, i / pieces(c)); float down = min(d.falls * d.lands - d.goes.y, 13.0f), a = Tau * r.y, t = max(s.age - d.waits - d.lands, 0.0f); float3 v;
        float3 goes = (float3(cos(a), 0.0f, sin(a)) * (0.10f + 0.30f * q.x) + sky * (0.12f + 0.40f * q.y)) * down + float3(d.goes.x, 0.0f, d.goes.z) * 0.25f;
        s.position = thrown(where_(d, d.lands) + sky * 0.03f, goes, 1.0f, 9.8f, t, v); lands(c, s.position, v); s.velocity = v;
    }
    else if (kind == 4u) { s.position = c.origin + (many(c) > 1u ? z * long_ * (((float)i + 0.5f) / (float)many(c)) : 0.0f); s.velocity = z; }
    else if (kind == 5u || kind == 8u) {
        float on = c.user0.y > 0.0f ? min(c.user0.y, long_) * r.x : long_ * r.x, a = Tau * r.y, t = max(s.age - runs * on / long_ - 0.03f * q.w, 0.0f);
        float3 goes = (side * cos(a) + up * sin(a)) * c.user0.w * (0.15f + 0.85f * q.x * q.x) + z * (q.y - 0.5f) * c.user0.w * 0.5f + sky * c.user0.w * 0.15f * q.z, v;
        s.position = thrown(c.origin + z * on, goes, kind == 5u ? c.user0.z : 0.4f, c.user1.x, t, v); lands(c, s.position, v); s.velocity = v;
    }
    else if (kind == 6u) {
        float on = long_ * ((float)i + r.x) / (float)many(c), a = Tau * r.y, t = max(s.age - runs * on / long_, 0.0f); float3 v;
        s.position = thrown(c.origin + z * on, (side * cos(a) + up * sin(a)) * c.user0.w * (0.2f + 0.8f * q.x), c.user0.z, 0.0f, t, v) - sky * c.user1.x * t * t / (t + 0.6f); s.velocity = v;
    }
    else if (kind == 7u) {              // only where the line is low enough over the ground, and the more the lower
        float on = long_ * ((float)i + r.x) / (float)many(c), a = Tau * r.y, t = max(s.age - runs * on / long_, 0.0f); float3 p = c.origin + z * on, v; p.y = floor_(c, p) + 0.1f;
        s.position = thrown(p, side * (r.y < 0.5f ? -1.0f : 1.0f) * c.user0.w * (0.25f + 0.75f * q.x) + z * (q.y - 0.5f) * c.user0.w * 0.4f + sky * c.user1.x * q.z, c.user0.z, 0.0f, t, v); s.velocity = v;
    }
    else if (kind == 9u) {              // the bolt's way: the same as ChainBolt.At
        float fast = max(c.numbers0.y, 1.0f), on = ((float)i + 0.5f * r.x) / (float)many(c), at = on * long_ / fast; float3 way = z * fast; way.y -= c.numbers0.z * at;
        s.position = c.origin + z * on * long_; s.position.y -= 0.5f * c.numbers0.z * at * at; s.velocity = way;
        s.position += (side * (r.y - 0.5f) + up * (r.z - 0.5f)) * 0.10f * saturate(s.age - at) * 4.0f;
    }
    else if (kind == 10u) {
        float open = c.user0.y * sqrt(r.x), a = Tau * r.y; float3 v, out_ = z * -c.user1.w;
        float3 goes = (out_ * cos(open) + (side * cos(a) + up * sin(a)) * sin(open)) * c.user0.w * (0.2f + 0.8f * q.x * q.x) + sky * 0.8f * q.y;
        s.position = thrown(c.origin + (side * (q.z - 0.5f) + up * (q.w - 0.5f)) * 0.25f, goes, c.user0.z, c.user1.x, s.age, v); if (c.user1.z < 0.3f) lands(c, s.position, v); s.velocity = v;
    }
    else if (kind == 11u) {             // where the chain runs off it, thrown on the way it turns: ahead over its top, and back under it
        float at = max(c.numbers0.y, 0.2f) * r.x, t = max(s.age - at, 0.0f), turn = (r.y < 0.62f ? 0.15f : 3.6f) + (r.z - 0.5f) * c.user0.y; float3 v;
        float3 out_ = z * sin(turn) + sky * cos(turn), way = z * cos(turn) - sky * sin(turn);
        float3 goes = (way * (0.75f + 0.25f * q.y) + out_ * 0.45f * q.z + side * (q.w - 0.5f) * 0.9f) * c.user0.w * (0.3f + 0.7f * q.x);
        s.position = thrown(c.origin + out_ * c.user1.w + side * (q.w - 0.5f) * 0.36f, goes, c.user0.z, c.user1.x, t, v); lands(c, s.position, v); s.velocity = v;
    }
    else if (kind == 12u) {
        float at = max(c.numbers0.y, 0.5f) * sqrt(r.x), t = max(s.age - at, 0.0f); float3 p = c.origin + z * long_ * r.y + sky * c.user1.x * (0.4f + 0.8f * r.z) * t;
        float3 bent = float3(sin(t * (2.0f + 3.0f * q.x) + Tau * q.y), 0.0f, cos(t * (1.7f + 3.0f * q.z) + Tau * q.w)) * 0.22f * saturate(t); s.position = p + bent + c.wind * 0.3f * t * t; s.velocity = sky * c.user1.x + bent * 2.0f;
    }
}

void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint kind = what(c), i = c.index; float4 r = own(c, i, 3u), q = own(c, i, 4u); float long_ = metres(c), runs = max(c.user1.w, 0.0f), fast = length(s.velocity);
    l.alpha *= soft(0.4f, 1.6f, length(c.cameraPosition - s.position));          // nothing flies into the camera
    if (kind <= 3u) {
        uint each = kind == 1u ? pieces(c) : 1u, piece = i % each; Drop d = drop(c, i / each); float t = s.age - d.waits, x = (float)piece / (float)each, big = 0.45f + 0.8f * d.r.w * d.r.w * d.r.w + 0.25f * d.r.z;
        float cools = saturate((s.life - s.age) / 0.35f);
        if (kind == 1u) {
            float after = t - c.user0.z * (float)piece, lies = soft(0.0f, 0.25f, t - d.rests);
            if (after <= 0.0f || (piece > 0u && (lies > 0.99f || after > d.rests))) { l.visible = false; return; }
            float q_ = 0.88f - 0.42f * x - 0.18f * t / (0.4f + big) - 0.30f * lies * saturate(t - d.rests);
            l.color *= heat(q_) * (1.0f - 0.35f * x); l.alpha *= cools * soft(0.02f, 0.22f, q_) * (1.0f - 0.55f * x);
            float wide = c.user1.z * big * (1.0f - 0.72f * x) * (1.0f + 0.3f * lies * (piece == 0u ? 1.0f : 0.0f)) * c.scale;
            l.scale = float3(wide, max(fast * c.user0.z * 2.3f + wide * 0.8f, wide), 1.0f); if (piece == 0u && lies > 0.0f) l.scale.y = wide * 0.7f;
        }
        else if (kind == 2u) {
            if (t <= 0.0f) { l.visible = false; return; }
            float q_ = 0.62f - 0.30f * t / (0.4f + big); l.color *= heat(q_); l.alpha *= cools * soft(0.05f, 0.4f, q_) * (1.0f - soft(0.0f, 0.4f, t - d.rests)); l.scale = c.user1.z * (0.6f + 0.5f * big) * c.scale;
        }
        else {                              // it lights the ground as it comes near, and lies there as a spot that cools
            float on = t - d.lands; if (on < -0.25f || d.at.y - floor_(c, d.at) > 500.0f) { l.visible = false; return; }
            float q_ = 0.84f - 0.40f * max(on, 0.0f) / (0.7f + big); l.color *= heat(q_); l.alpha *= cools * soft(0.03f, 0.35f, q_) * (on < 0.0f ? 0.5f * soft(-0.25f, 0.0f, on) : 1.0f);
            l.scale *= c.user1.z * big * (on < 0.0f ? 1.6f : 1.0f + 0.25f * soft(0.0f, 0.1f, on)) * c.scale; l.roll = Tau * d.r.x;
        }
    }
    else if (kind == 13u) {
        Drop d = drop(c, i / pieces(c)); float t = s.age - d.waits - d.lands, x = t / (0.22f + 0.45f * q.z * q.z); if (t <= 0.0f || x >= 1.0f || d.at.y - floor_(c, d.at) > 500.0f) { l.visible = false; return; }
        float wide = c.user1.z * (0.5f + 0.9f * q.w * q.w) * c.scale; l.color *= heat(0.9f - 0.65f * x); l.alpha *= 1.0f - x * x; l.scale = float3(wide, max(wide, wide * 0.6f + 0.03f * fast), 1.0f);
    }
    else if (kind == 4u) {
        float on = ((float)i + 0.5f) / (float)many(c), t = s.age - runs * on; if (t <= 0.0f) { l.visible = false; return; }
        l.alpha *= exp(-t * 15.0f); l.color *= heat(0.84f - t * 3.0f); float wide = c.user1.z * (0.55f + 0.7f * r.x) * (1.0f + 2.0f * t);
        l.scale = float3(wide, many(c) > 1u ? long_ / (float)many(c) * (1.5f + 0.5f * r.y) : wide, 1.0f) * c.scale;
    }
    else if (kind == 5u || kind == 10u || kind == 11u) {
        float t = s.age - (kind == 5u ? runs * (c.user0.y > 0.0f ? min(c.user0.y, long_) * r.x : long_ * r.x) / long_ + 0.03f * q.w : kind == 11u ? max(c.numbers0.y, 0.2f) * r.x : 0.0f), all = max(s.life - (s.age - t), 0.05f), x = t / all;
        if (t <= 0.0f) { l.visible = false; return; }
        float wide = c.user1.z * (0.5f + 0.9f * q.z * q.z) * c.scale;
        if (kind == 10u && c.user1.y <= 0.0f) { l.scale *= 0.5f + 0.9f * q.z * q.z; }                  // dust or a splinter: what the block says
        else { l.color *= heat(c.user1.y + 0.12f * q.y - 0.75f * x); l.alpha *= 1.0f - x * x; l.scale = float3(wide, max(wide, wide * 0.6f + 0.028f * fast), 1.0f); }
    }
    else if (kind == 6u || kind == 7u) {
        float on = ((float)i + r.x) / (float)many(c), t = s.age - runs * on; if (t <= 0.0f) { l.visible = false; return; }
        float x = saturate(t / max(s.life - runs * on, 0.1f)); l.alpha *= soft(0.0f, 0.06f, t) * (1.0f - x) * (1.0f - x);
        if (kind == 6u) l.scale = lerp(c.user1.y, c.user1.z, sqrt(x)) * (0.6f + 0.8f * r.z) * c.scale;
        else { float3 p = c.origin + ahead(c) * long_ * on; float high = p.y - floor_(c, p); l.alpha *= 1.0f - soft(c.user1.y * 0.35f, c.user1.y, high); l.scale = c.user1.z * (0.45f + 0.75f * sqrt(x)) * (0.6f + 0.8f * r.z) * c.scale; }
    }
    else if (kind == 8u) { float on = c.user0.y > 0.0f ? min(c.user0.y, long_) * r.x : long_ * r.x, t = s.age - runs * on / long_; l.alpha *= t > 0.0f ? saturate((s.life - s.age) / 0.2f) : 0.0f; l.scale *= c.user1.z * (0.5f + 1.0f * q.z * q.z); }
    else if (kind == 9u) {
        float on = ((float)i + 0.5f * r.x) / (float)many(c), t = s.age - on * long_ / max(c.numbers0.y, 1.0f); if (t <= 0.0f) { l.visible = false; return; }
        float x = saturate(t / 0.55f); l.alpha *= (1.0f - x) * (1.0f - x) * soft(0.0f, 0.03f, t) * (1.0f - 0.55f * on); l.scale = float3(c.user1.z * (0.5f + 2.6f * x) * (0.8f + 0.4f * r.w), long_ / (float)many(c) * 1.9f, 1.0f) * c.scale;
    }
    else if (kind == 12u) {
        float t = s.age - max(c.numbers0.y, 0.5f) * sqrt(r.x), x = t / 1.4f; if (t <= 0.0f || x >= 1.0f) { l.visible = false; return; }
        l.color *= heat(c.user1.y - 0.55f * x) * (0.75f + 0.25f * sin(t * 19.0f + Tau * q.x)); l.alpha *= (1.0f - x) * soft(0.0f, 0.1f, t); l.scale = c.user1.z * (0.5f + 0.9f * q.z * q.z) * c.scale;
    }
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
