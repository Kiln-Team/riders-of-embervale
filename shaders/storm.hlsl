// Her storm, the ring of fire: it lights up far outside, closes in, and stands there until the wind is over (blocks/dragon.vfx.json, "dragon-storm-ring"). The wind is in gust.hlsl.
//
// The ring is where the code says at this moment, and the same code says whom it burns (src/Dragon/Show/Storm.cs): the shader has no time table of its own.
//   number0      how far out it stands, sixteenths of a metre + 1024 x how it flares in a gust (0 to 63) + 65536 x how high it has grown (0 to 63; 0: there is none) + 4194304 by day
//   number1..7, user0, user1.x: storm_places.hlsli
//   user1.w      flames: how many fires in tall clumps their sheet holds x 1000 + pictures in each, 24 a second; after them comes one of low tongues (art/dragon/fx/groundfire/); coals: how many pictures
//
//   what a piece is     0 sheets of flame, one beside the other: the wall     1 coals, flat on the ground: along the ring and on all it has run over     2 single high flames, only near the camera
//                       3 flames that a gust tears off it                     4 sparks                             6 fire that shoots ahead of it while it runs in     7 what burns on behind it     8 the soot in the wall, low and dark, before which its flames stand out
#include "kiln_hooks.hlsl"
#include "storm_places.hlsli"

// ---- the ring, now
struct Ring { float far; float flare; float grown; float runs; };
Ring ring(KilnContext c)
{
    uint w = (uint)(max(c.numbers0.x, 0.0f) + 0.5f);
    Ring g;
    g.far = (float)(w & 1023u) / 16.0f; g.flare = (float)((w >> 10) & 63u) / 63.0f; g.grown = (float)((w >> 16) & 63u) / 63.0f;
    g.runs = smoothstep(Stands + 0.1f, Stands + 1.6f, g.far);
    return g;
}

// Everything that leans: `foot` stands on the ground, and a picture `tall` metres high leans outward by `lean` (radians). The one place where a flame gets its foot.
float3 stands(float3 foot, float3 out_, float tall, float lean, float under) { return foot + (out_ * sin(lean) + float3(0.0f, cos(lean), 0.0f)) * tall * (0.5f - under); }

// The one place where a flame gets its picture: the second at which its sheet is, for one that burns since `t`; `r` and `q`, 0 to 1, are its own: they play different fires, each from a moment and at a speed of its own. `q` 1 and more: the low tongues.
float picture(KilnContext c, float t, float r, float q)
{
    float tall = max(floor(c.user1.w / 1000.0f + 0.001f), 1.0f), each = max(c.user1.w - 1000.0f * tall, 1.0f), fire = q < 1.0f ? min(floor(q * tall), tall - 1.0f) : tall;
    return (fire * each + min(fmod(r * each + t * 24.0f * (0.88f + 0.24f * frac(q * 7.0f)), each), each - 0.01f)) / 24.0f;
}
// Its colours are in the picture; a sinking one is redder.
float3 burnt(float hot, float grown) { return lerp(float3(0.75f, 0.34f, 0.22f), float3(1.05f, 1.05f, 1.05f), saturate(1.7f * hot - 0.25f) * grown); }
static const float Fills = 1.0f / 0.57f;                 // so much higher than its flames is a picture of them

// How high the wall is there, 1 on the whole: tongues twice as high that wander along it, and low places between them, no two alike. All that is part of it goes by this.
float tongues(float a, float t)
{
    float slow = 0.5f + 0.5f * sin(3.0f * a - 0.31f * t + 1.4f * sin(2.0f * a + 0.23f * t)), quick = 0.5f + 0.5f * sin(13.0f * a + 0.9f * t + 2.3f * sin(5.0f * a - 0.6f * t));
    float high = saturate(sin(8.0f * a + 0.55f * t + 1.9f * sin(3.0f * a - 0.37f * t)) * (0.8f + 0.35f * sin(4.0f * a + 0.9f * t)));
    return 0.60f + 0.32f * slow + 0.42f * quick * quick + 0.70f * high * high * high;
}
// And its line: no drawn circle.
float strays(float a) { return 0.55f * sin(5.0f * a + 1.7f * sin(3.0f * a)) + 0.45f * sin(11.0f * a + 2.0f); }
// Which way its top hangs (radians, outward): in, over the player, as long as it runs in on them; out only when a gust drives it.
float leans(Ring g, float r) { return 0.02f - 0.46f * g.runs * (0.8f + 0.4f * r) + 0.62f * g.flare * (0.8f + 0.4f * r); }
// It comes up out of the ground and sinks into it from its top down.
float rises(Ring g) { return lerp(0.05f, 1.0f, g.grown); }
float there(Ring g, float r) { return saturate(g.grown * 9.0f - 1.5f * r); }
// By day a flame that comes or goes does it by its height: a pale one is a pink rag before the sky.
bool byDay(KilnContext c) { return c.numbers0.x > 4194303.5f; }
float shown(KilnContext c, float much) { return byDay(c) ? smoothstep(0.0f, 0.22f, much) : much; }
float burns(Ring g) { return smoothstep(0.12f, 0.42f, g.grown); }          // what flies and licks: none of it over coals

// ---- the ring
Piece wall(KilnContext c, Ring g, float t)
{
    Piece p;
    Place k = place(c, 4.0f);
    float4 r = its(c, k, 1u), h = its(c, k, 2u);
    float row = (float)(k.seed % 4u);                       // four rows one behind the other: in front low and bright ones that lean ahead, high and dark red ones behind
    float all = many(c) * (1.0f - c.user1.x), gap = Tau * g.far / max(all, 1.0f);
    float high = lerp(2.4f, 7.2f, row / 3.0f) * (0.75f + 0.5f * r.z) * tongues(k.a + 0.12f * (h.z - 0.5f), t) * rises(g) * (1.0f + 0.42f * g.flare) * (1.0f + 0.45f * saturate((g.far - Stands) / 14.0f)) * Fills;        // far out it is higher, or it would be a line on the horizon
    if (byDay(c)) high *= (0.25f + 0.75f * k.seen) * (row < 0.5f ? 1.75f : row < 1.5f ? 1.40f : 1.0f);       // the two rows in front close its lower half
    float lean = leans(g, r.w) * (1.35f - 0.15f * row);
    p.way = way(k.a);
    p.at = stands(at(c, k.a, g.far + strays(k.a) - 1.2f + 0.9f * row + 1.8f * (r.w - 0.5f), 0.0f), p.way, high, lean, 0.03f + 0.05f * h.x + (byDay(c) ? 0.05f : 0.0f));       // solid flames show it when they don't quite stand on the ground
    p.size = float2((k.near_ ? lerp(3.4f, 6.4f, r.x) : clamp(gap * 3.6f, 5.2f, 11.0f) * (0.75f + 0.5f * r.x)) * (0.8f + 0.1f * row), high);
    p.size.x = max(p.size.x, 0.72f * high);
    p.turn = lean * min(1.0f, 2.8f / p.size.x);              // a wide one turned as far as it leans would lift its foot off the ground
    p.heat = 0.90f - 0.13f * row + 0.14f * (r.w - 0.5f) + 0.20f * g.flare - 0.25f * (1.0f - g.grown);
    // In front the low tongues, behind them the clumps: these fill only the middle of their picture.
    p.pick = h.y + (row < 0.5f ? 1.0f : 0.0f); p.size.x *= row < 0.5f ? 1.25f : 1.55f;
    p.alpha = shown(c, there(g, r.x) * k.seen); p.round = r.y;
    return p;
}
// What glows on the ground: along its foot, and on all that it has run over. It is still there when the wall has sunk.
Piece coals(KilnContext c, Ring g, float t, float from)
{
    Piece p;
    Place k = place(c, 4.0f);
    float4 r = its(c, k, 1u);
    bool foot = (k.seed % 5u) < 2u;
    float behind = k.near_ ? Stands + 1.0f + 9.0f * r.x : sqrt(lerp((Stands + 1.0f) * (Stands + 1.0f), from * from, r.x)), far = foot ? g.far + strays(k.a) + 1.6f * (r.x - 0.3f) : behind;
    float on = foot ? 1.0f : smoothstep(far + 0.6f, far - 1.4f, g.far) * step(far, from), s = (k.near_ ? 3.6f : 5.6f) * (0.8f + 0.5f * r.y);
    p.way = way(k.a); p.at = at(c, k.a, far, 0.07f + 0.05f * r.z); p.size = float2(s, s); p.turn = Tau * r.w;
    p.heat = lerp(0.55f, 1.0f, g.grown) * saturate(g.grown * 11.0f) * (0.84f + 0.16f * sin(t * (1.3f + 1.9f * r.x) + 6.0f * r.w)); p.alpha = on * saturate(g.grown * 14.0f - r.z) * k.seen; p.round = r.y; p.pick = 0.0f;
    return p;
}
// By day only: a low, torn bank of soot and hot haze, three metres high, that the flames stand out against. Always on that side of them where the camera isn't.
Piece soot(KilnContext c, Ring g, float t)
{
    Piece p;
    Place k = place(c, 4.0f);                              // its layer has no share near the camera: two or three of them lie over one another everywhere, and all of them together cover at most 40 %
    float4 r = its(c, k, 1u);
    float gap = Tau * g.far / many(c), now = 0.618f * (float)k.seed + 0.25f * t, q = frac(now);       // it rolls on: one goes as the one beside it comes, or they would be thick here and nothing there
    float4 h = its(c, k, 2u + (uint)now);
    float high = (3.1f + 0.5f * h.x) * lerp(0.8f, 1.0f, q) * rises(g) * (1.0f + 0.08f * g.flare), lean = 0.6f * leans(g, r.w);
    p.way = way(k.a);
    p.at = stands(at(c, k.a + (h.y - 0.5f) * 1.2f / g.far, g.far + strays(k.a) + lerp(-2.4f, 2.2f, smoothstep(g.far + 2.5f, g.far - 2.5f, camera(c).y)) + 0.8f * (r.w - 0.5f), 0.0f), p.way, high, lean, 0.04f);
    p.size = float2(clamp(1.9f * gap, 6.0f, 11.0f) * (0.85f + 0.3f * h.z), high); p.turn = lean * 0.4f; p.heat = h.w;
    p.alpha = 0.25f * smoothstep(0.0f, 0.4f, q) * smoothstep(1.0f, 0.6f, q) * there(g, r.x) * burns(g) * k.seen; p.round = frac(r.w + 0.12f * t); p.pick = 0.0f;
    return p;
}
Piece flame(KilnContext c, Ring g, float t)
{
    Piece p;
    Place k = place(c, 6.0f);
    float4 r = its(c, k, 1u);
    float high = lerp(1.9f, 3.9f, r.y * r.y) * tongues(k.a, t) * (1.0f + 0.45f * g.flare) * rises(g) * (1.0f + 0.08f * sin(t * (4.0f + 3.0f * r.x) + 6.0f * r.w)) * (byDay(c) ? 0.62f : 1.0f), lean = leans(g, r.z);      // by day their thin tips stay before the wall
    p.way = way(k.a); p.at = stands(at(c, k.a, g.far + strays(k.a) - 1.2f + 3.4f * r.z, 0.0f), p.way, high, lean, 0.12f);
    p.size = float2(high * 0.85f, high); p.turn = lean; p.heat = 0.74f - 0.22f * r.z + 0.16f * (r.w - 0.5f) + 0.2f * g.flare;
    p.alpha = there(g, r.x) * burns(g) * k.seen; p.round = r.w; p.pick = r.x;
    return p;
}
Piece finger(KilnContext c, Ring g, float t)
{
    Piece p;
    Place k = place(c, 5.0f);
    float4 r = its(c, k, 1u);
    float x = t / (0.38f + 0.2f * r.x) + r.y, q = frac(x);
    float4 h = its(c, k, 2u + (uint)x);
    p.way = -way(k.a) + float3(0.0f, 0.2f + 0.5f * h.w, 0.0f);
    p.at = at(c, k.a + (h.x - 0.5f) * 0.05f, g.far - 0.6f - 2.2f * q, 0.5f + 0.7f * h.z * (1.0f - 0.4f * q));
    float s = lerp(1.7f, 3.0f, h.y); p.size = float2(s * 0.8f, s); p.turn = 0.0f; p.heat = 0.78f - 0.35f * q;
    p.alpha = sin(Pi * q) * g.runs * burns(g) * k.seen; p.round = 0.15f + 0.4f * q;
    p.pick = 0.0f;
    return p;
}
// All the ground it has run over burns until the storm is over, and it hurts there: flames of their own out there, from where it lit up (`from`) to where it is now. Fewer and larger ones all round, and many near the camera.
Piece leftover(KilnContext c, Ring g, float t, float from)
{
    Piece p;
    Place k = place(c, 5.0f);
    float4 r = its(c, k, 1u);
    float middle = clamp(camera(c).y, Stands + 5.0f, max(from - 5.0f, Stands + 5.0f));
    float far = k.near_ ? middle + 12.0f * (r.x - 0.5f) : sqrt(lerp((Stands + 1.5f) * (Stands + 1.5f), from * from, r.x)), on = smoothstep(far - 0.6f, far - 2.4f, g.far) * step(far, from);
    float high = lerp(0.75f, 1.9f, r.y * r.y) * (k.near_ ? 1.0f : 1.45f) * (byDay(c) ? 0.25f + 0.75f * on * k.seen : 0.5f + 0.5f * on) * rises(g) * (1.0f + 0.4f * g.flare) * Fills, lean = 0.05f + 0.4f * g.flare;
    p.way = way(k.a); p.at = stands(at(c, k.a, far, 0.0f), p.way, high, lean, 0.06f);
    p.size = float2(high * lerp(1.5f, 2.3f, r.w), high); p.turn = lean; p.heat = 0.66f + 0.2f * (r.w - 0.5f); p.alpha = shown(c, on * there(g, r.z) * k.seen); p.round = r.w; p.pick = r.z * 1.6f; p.size.x *= 1.3f;
    return p;
}
Piece piece(KilnContext c, float t, float from)
{
    uint kind = what(c);
    Ring g = ring(c);
    if (kind == 0u) return wall(c, g, t);
    if (kind == 1u) return coals(c, g, t, from);
    if (kind == 2u) return flame(c, g, t);
    if (kind == 8u) return soot(c, g, t);
    if (kind == 6u) return finger(c, g, t);
    return leftover(c, g, t, from);
}

void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = 0.0f; s.age = 0.0f; s.life = 1000.0f; s.spin = 0.0f;
    s.velocity = float3(0.0f, 0.0f, 0.0f);
}
// What the ring throws off goes its own way from tick to tick: it feels the gust that comes while it flies.
void throws(inout KilnSprite s, KilnContext c)               // 3, 4
{
    uint kind = what(c);
    Ring g = ring(c);
    Place k = place(c, 5.0f);
    float4 r = its(c, k, 1u);
    float lasts = kind == 3u ? 0.55f + 0.35f * r.x : 1.1f + 1.1f * r.x, now = s.aux / lasts + r.y, before = (s.aux - c.dt) / lasts + r.y, q = frac(now);
    if (floor(now) != floor(before) || s.aux <= c.dt * 1.5f) {
        float4 h = its(c, k, 3u + (uint)now);
        float tall = (kind == 3u ? lerp(2.0f, 3.6f, h.x) : lerp(0.3f, 3.6f, h.x)) * (0.7f + 0.5f * g.flare) * tongues(k.a, s.aux) * rises(g);
        s.position = at(c, k.a + (h.y - 0.5f) * 0.08f, g.far + 0.3f + 1.2f * g.flare * h.x + (h.z - 0.5f), tall);
        s.velocity = way(k.a) * (0.5f + 5.0f * g.flare * h.w) + float3(0.0f, 1.8f + 2.6f * h.z, 0.0f);
    }
    float3 out_ = s.position - c.origin; out_.y = 0.0f; out_ = normalize(out_ + float3(0.0001f, 0.0f, 0.0f));
    float3 wind = out_ * (0.8f + 10.0f * g.flare) + float3(0.0f, 2.6f - 0.6f * g.flare, 0.0f) + kiln_curl(s.position * 0.35f, 0.0f) * (kind == 4u ? 2.6f : 1.2f);
    s.velocity += (wind - s.velocity) * (1.0f - exp(-2.2f * c.dt));
    s.life = 1000.0f; s.age = 1000.0f * clamp(q * 0.85f + 0.1f, 0.0f, 0.98f); s.roll = q; s.spin = 0.0f;
}
void flow(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    s.aux += c.dt; s.life = 1000.0f;
    if (kind == 3u || kind == 4u) { throws(s, c); return; }
    s.spin = max(s.spin, ring(c).far);                    // how far out it was at first
    Piece p = piece(c, s.aux, s.spin);
    s.velocity = float3(0.0f, 0.0f, 0.0f); s.position = p.at;
    if (kind == 0u || kind == 7u) s.age = picture(c, s.aux, p.round, p.pick);                  // their flames run on
    else if (kind == 1u) s.age = (min(floor(p.round * c.user1.w), c.user1.w - 1.0f) + 0.5f) / 24.0f;
    else if (kind == 2u) s.age = s.aux + p.round * 16.0f / 15.0f;                                 // 16 pictures, 15 a second
    else s.age = 1000.0f * clamp(p.round, 0.0f, 0.98f);
}
void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    float eye = distance(s.position, c.cameraPosition);
    float3 across = cross(c.cameraUp, c.cameraForward);
    if (kind == 3u || kind == 4u) {
        Ring g = ring(c);
        Place k = place(c, 5.0f);
        float4 r = its(c, k, 1u);
        float q = s.roll;
        if (kind == 3u) {
            float side = dot(s.velocity, across), up = dot(s.velocity, c.cameraUp); l.roll = side * side + up * up > 0.0001f ? atan2(-side, up) : 0.0f;
            if (byDay(c)) { float3 o = s.position - c.origin; l.alpha *= 1.0f - smoothstep(1.7f, 2.9f, o.y - ground(c, atan2(o.x, o.z), length(o.xz))); }       // before the sky it would be such a rag, too
            l.scale *= (1.5f + 1.2f * r.z) * c.user0.w; l.alpha *= sin(Pi * q) * saturate(0.15f + 1.6f * g.flare - 0.5f * r.w) * burns(g) * k.seen; l.color *= heat(0.78f - 0.35f * q) * c.user0.z;
        } else { l.scale *= (0.6f + 0.8f * r.w) * c.user0.w; l.alpha *= saturate(q * 8.0f) * (1.0f - smoothstep(0.7f, 1.0f, q)) * step(r.z, 0.4f + 0.7f * g.flare) * burns(g) * k.seen; l.color *= heat(0.95f - 0.4f * q) * c.user0.z; }
    }
    else {
        Piece p = piece(c, s.aux, s.spin);
        l.scale.xy *= p.size * c.user0.w; l.alpha *= p.alpha;
        if (kind == 0u || kind == 7u) l.color *= burnt(p.heat, ring(c).grown) * c.user0.z;
        else if (kind == 1u) { l.color *= lerp(float3(0.16f, 0.022f, 0.008f), float3(1.0f, 1.0f, 1.0f), p.heat) * c.user0.z; l.scale.z = l.scale.x; l.roll = p.turn; thins(l, c); return; }       // it lies flat: its length is z
        else if (kind == 8u) l.color *= lerp(float3(0.130f, 0.042f, 0.015f), float3(0.060f, 0.030f, 0.020f), p.heat);
        else l.color *= heat(p.heat) * c.user0.z;
        float side = dot(p.way, across);
        if (kind == 0u) { l.roll = -p.turn * side; l.scale.x *= lerp(1.0f, 0.5f, side * side); }                                // leans outward as one sees it; along the line of sight they are narrower, not a bundle one behind the other
        else if (kind == 2u || kind == 7u) l.roll = -p.turn * side;
        else if (kind == 6u) { float y = dot(p.way, c.cameraUp); l.roll = side * side + y * y > 0.0001f ? atan2(-side, y) : 0.0f; l.scale.y *= 0.55f + 0.75f * saturate(sqrt(side * side + y * y)); }
        else l.roll = p.turn;
        l.alpha *= smoothstep(0.6f, 3.4f, eye - 0.1f * l.scale.x);
    }
    thins(l, c);
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
