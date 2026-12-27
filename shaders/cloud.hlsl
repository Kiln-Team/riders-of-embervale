// The fire cloud: her breath strikes the ground under her, and burning air runs out from there over the ground on all sides (blocks/dragon.vfx.json, "dragon-belly").
//
// Where the fire is, is worked out in ONE way, here and in src/Dragon/Show/FireCloud.cs, which says whom it hurts: same numbers, same names (FireCloudTests compares them).
// Its middle walks back under her with the breath while it grows: on the ground, T seconds after the breath began,
//     Left = (1 - T / Grows) ^ Eases     1 at the start, 0 when it is full
//     middle = Middle + Walks * Left     metres ahead of her root (less if a wall is close ahead: `Goes`)
//     front  = Full - Opens * Left       metres round that middle
// The ground: at 14 bearings round the last middle, how far of `Full` it gets, and how high the ground lies there. Two bearings lie in each of number1 to number7: see `bearings`.
//
//   number0      0. 1: a server that shows less: only what carries the look, and every other piece of that. Below 0: broken off, it is gone within half a second
//   number1..7   (reach a + 64 x height a) + 4096 x (reach b + 64 x height b); reach in fiftieths of `Full`, height in eighths of a metre, 32 is level. 0: level ground, nothing in the way
//
//   user0.x  what a piece is, + 256 if it carries the look (from far away only those are drawn)
//     0 the front: a roll of fire that turns over itself      1 the cloud behind it: billows that rise and turn over      2 flames that lick out of it
//     3 smoke at its edge and on top                          4 sparks                                                    5 burnt ground
//     6 flames of the patches that burn on (the sheet of blaze.hlsl) 7 their glow                                                8 dust and grass before the front
//     9 the bed: large flat pieces on the ground, so that no grass is seen through the fire                                   10 flames that shoot out of the front, low over the ground
//   user0.y  how many of them        user0.z  how bright, 1 is as the ramp says        user0.w  how large, a factor        user1.x  seconds of one billow; of a 6: pictures in one fire of the sheet
#include "kiln_hooks.hlsl"

static const float Pi = 3.14159265f;
static const float Middle = 1.0f, Walks = 3.2f, Full = 11.0f, Opens = 9.5f, Grows = 1.4f, Eases = 1.7f;
static const float High = 2.9f, Falls = 2.3f;               // how high the cloud stands in its middle, and by how much less at its rim
static const float Presses = 1.65f, Lies = 2.0f;            // her body comes down again: from then to then the cloud is pressed flat
static const float Tears = 1.8f, Gone = 2.5f;               // it thins out from then on, and is gone
static const float Cools = 5.9f;                            // until then the patches burn
static const float Bearings = 14.0f;
static const float3 Patches[6] = { float3(0.6f, 2.6f, 1.9f), float3(-2.9f, 4.4f, 1.5f), float3(4.3f, 0.7f, 1.6f), float3(-4.6f, -1.2f, 1.7f), float3(1.8f, -4.2f, 1.6f), float3(3.6f, 6.0f, 1.4f) };    // right, ahead, how wide

float4 mixes(uint seed)                 // four numbers out of one, 0 to 1
{
    uint4 h = seed + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}
uint what(KilnContext c) { return (uint)(c.user0.x + 0.5f) % 32u; }
bool carries(KilnContext c) { return c.user0.x > 255.5f; }
float4 own(KilnContext c, uint more) { return mixes(c.index * 7919u + what(c) * 104729u + asuint(c.origin.x) + asuint(c.origin.z) * 31u + more * 15485863u); }

// ---- the front
float left_(float t) { return pow(1.0f - saturate(t / Grows), Eases); }
float word(KilnContext c, uint i) { return i < 4u ? c.numbers0[i] : c.numbers1[i - 4u]; }
float2 lies(KilnContext c, uint i)      // bearing i: how far of `Full` it gets, and how many metres higher the ground lies there
{
    uint w = (uint)(word(c, 1u + i / 2u) + 0.5f);
    if (w == 0u) return float2(1.0f, 0.0f);
    w = (i & 1u) == 1u ? w >> 12 : w & 4095u;
    return float2((float)(w & 63u) / 50.0f, ((float)(w >> 6) - 32.0f) / 8.0f);
}
float2 bearings(KilnContext c, float a)
{
    float x = frac(a / (2.0f * Pi) + 1.0f) * Bearings;
    uint i = (uint)x % 14u;
    return lerp(lies(c, i), lies(c, (i + 1u) % 14u), frac(x));
}
// With a wall close ahead of her it doesn't begin beyond that.
static float Goes;                      // so far at most; `piece` works it out once
// When the front comes over a place, `p` to the right and ahead of the last middle and already divided by the reach there.
float comes(float2 p)
{
    float a = Opens * Opens - Walks * Walks, b = 2.0f * Full * Opens - 2.0f * Walks * p.y, k = Full * Full - dot(p, p);
    float left = saturate((b - sqrt(max(b * b - 4.0f * a * k, 0.0f))) / (2.0f * a));
    return Grows * (1.0f - pow(left, 1.0f / Eases));
}
float top(float far, float t) { return (High - Falls * far * far) * lerp(1.0f, 0.42f, smoothstep(Presses, Lies, t)); }

// ---- places
void ways(KilnContext c, out float3 right, out float3 ahead)
{
    ahead = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f));
    ahead.y = 0.0f;
    ahead = dot(ahead, ahead) > 0.0001f ? normalize(ahead) : float3(0.0f, 0.0f, 1.0f);
    right = float3(ahead.z, 0.0f, -ahead.x);
}
// `r` metres from a middle that lies `mid` ahead of her root, on bearing a, `y` over the ground there.
float3 at(KilnContext c, float mid, float a, float r, float y)
{
    float3 right, ahead;
    ways(c, right, ahead);
    float2 l = bearings(c, a);
    return c.origin + (right * sin(a) * r + ahead * (mid + cos(a) * r)) * c.scale + float3(0.0f, y * c.scale + l.y * min(r / Full, 1.2f), 0.0f);
}

struct Piece { float3 at; float3 way; float turn; float heat; float size; float alpha; float round; };

// The roll at the front: it goes round and round about its own axis, over the top outwards and down at the nose.
Piece front(KilnContext c, float t)
{
    Piece p;
    float4 r = own(c, 0u);
    float many = max(c.user0.y, 1.0f), a = 2.0f * Pi * ((float)c.index + 0.9f * r.x) / many;
    float left = left_(t), all = bearings(c, a).x, lobe = 0.93f + 0.07f * sin(a * 7.0f + 2.0f * sin(a * 3.0f + t * 1.4f));
    float runs = (Full - Opens * left) * all * lobe, grown = saturate(t / 0.35f), wide = lerp(1.05f, 0.44f, pow(saturate(1.0f - left), 1.5f)) * grown * (0.8f + 0.4f * mixes((uint)(a * 3.0f) * 7919u + asuint(c.origin.x)).x);
    float speed = Opens * Eases / Grows * pow(max(left, 0.0001f), 1.0f - 1.0f / Eases);         // metres a second, now
    float turned = 6.2831853f * r.y + (Full - Opens * left) / 1.15f + 1.6f * t;                 // it rolls over the ground as a wheel does
    float out_ = runs - wide * 1.15f + wide * sin(turned) * (0.7f + 0.3f * r.z), up = wide * (1.05f + cos(turned) * (0.7f + 0.3f * r.z));
    p.at = at(c, Middle + Goes * left, a, max(out_, 0.2f), up * lerp(1.0f, 0.55f, smoothstep(Presses, Lies, t)));
    float3 right, ahead; ways(c, right, ahead);
    p.way = right * sin(a) + ahead * cos(a);
    p.turn = -turned;
    bool crust = (c.index % 3u) == 0u;          // every third is half burnt out: dark red between the glowing ones, and never at the bottom
    p.heat = 0.60f - (crust ? 0.30f : 0.16f) * smoothstep(-0.2f, 0.8f, cos(turned)) + 0.20f * (r.w - 0.5f) + 0.12f * saturate(speed / 10.0f);
    p.size = (0.75f + 2.7f * wide) * (0.75f + 0.5f * r.w);
    float mine = lerp(Tears - 0.05f, Tears + 0.2f, r.z);
    p.alpha = saturate(t * 12.0f) * (1.0f - smoothstep(mine, mine + 0.4f, t));
    p.heat -= 0.35f * smoothstep(mine - 0.2f, mine + 0.4f, t);
    p.round = 0.05f + 0.45f * frac(r.w + t * 0.35f);
    return p;
}
// The cloud behind it. Each piece has its place and begins when the front goes over it; there it bursts up, turns over, sinks away and comes again, a little elsewhere.
Piece billow(KilnContext c, float t, bool tongue)
{
    Piece p;
    float4 r = own(c, 1u);
    float many = max(c.user0.y, 1.0f), far = sqrt(((float)c.index + 0.5f) / many) * (tongue ? 0.93f : 0.90f), a = c.index * 2.399963f + (tongue ? 1.1f : 0.0f);
    float2 flat_ = float2(sin(a), cos(a)) * far * Full;
    float from = comes(flat_), since = t - from, lasts = c.user1.x * (0.8f + 0.4f * r.x), rounds = since / lasts;
    if (since < 0.0f) rounds = 0.0f;
    float4 h = own(c, 2u + (uint)rounds);
    float q = frac(rounds), all = bearings(c, a).x, high = top(far, t);
    // over the ground: thrown out behind the front, then carried on slowly
    float thrown = 1.9f * exp(-5.0f * max(since, 0.0f)), drifts = (h.x - 0.5f) * 1.3f, on = 0.75f * q;
    float roll = 6.2831853f * (far * Full / 5.5f - 0.55f * max(since, 0.0f)) + h.y * 1.2f;       // neighbours turn together: whole waves of it roll outwards
    float cell = tongue ? 0.0f : 0.5f * saturate(high / 2.0f);
    float r_ = far * Full * all - thrown + on + drifts + cell * sin(-roll), y;
    if (tongue) y = high * lerp(0.42f, 0.62f, h.z);
    else y = high * (lerp(0.14f, 0.62f, h.z) + 0.30f * q) + cell * cos(roll) * 0.6f;
    float3 right, ahead; ways(c, right, ahead);
    p.way = right * sin(a) + ahead * cos(a);
    p.turn = 6.2831853f * h.w - 1.5f * q;
    bool crust = h.x > 0.62f;
    if (crust && !tongue) y = max(y, 0.62f * high);
    p.at = at(c, Middle, a + (h.w - 0.5f) * 0.25f, max(r_, 0.1f), max(y, 0.25f));
    p.heat = (crust ? 0.40f : 0.68f) - 0.24f * saturate(y / max(high, 0.5f)) - 0.18f * q + 0.18f * (h.w - 0.5f) + 0.08f * sin(roll);
    p.size = lerp(1.9f, 3.5f, pow(q, 0.55f)) * lerp(1.25f, 0.50f, far * far) * (0.75f + 0.5f * h.y);
    float mine = tongue ? lerp(Tears + 0.1f, Gone - 0.45f, r.w) : lerp(Tears - 0.05f, Tears + 0.3f, r.w * 0.5f + 0.5f * (1.0f - far)), torn = smoothstep(mine, mine + 0.45f, t);
    p.alpha = since < 0.0f ? 0.0f : saturate(q * 7.0f) * (1.0f - smoothstep(0.62f, 1.0f, q)) * (1.0f - torn);
    if (crust && !tongue) p.alpha *= 0.72f;
    p.heat -= 0.4f * torn;
    p.size *= 1.0f + 0.45f * torn;
    p.round = 0.05f + 0.5f * q;
    if (tongue) { p.turn = 0.0f; p.size = lerp(3.3f, 1.7f, far) * (0.7f + 0.5f * h.y) * lerp(1.0f, 0.6f, smoothstep(Presses, Lies, t)); p.heat = 0.68f + 0.14f * h.x - 0.25f * torn; p.alpha = since < 0.0f ? 0.0f : sin(Pi * q) * (1.0f - torn); }
    return p;
}
Piece smoke(KilnContext c, float t)
{
    Piece p;
    float4 r = own(c, 3u);
    float many = max(c.user0.y, 1.0f), a = 2.0f * Pi * ((float)c.index + 0.8f * r.x) / many, from = 0.35f + 1.35f * r.y, q = saturate((t - from) / (1.3f + 0.7f * r.z));
    float left = left_(from), all = bearings(c, a).x, r_ = (Full - Opens * left) * all * (0.80f + 0.16f * r.w);
    p.at = at(c, Middle + Goes * left, a, r_ + 1.2f * (1.0f - exp(-2.0f * q)), top(min(r_ / Full, 1.0f), t) * 0.8f + 0.5f + 1.7f * q);
    p.way = float3(0.0f, 1.0f, 0.0f); p.turn = 6.2831853f * r.z + q * (r.x - 0.5f);
    p.heat = 0.0f; p.size = lerp(1.1f, 3.4f, sqrt(q)) * (0.8f + 0.4f * r.x);
    p.alpha = t < from ? 0.0f : saturate(q * 5.0f) * (1.0f - smoothstep(0.35f, 1.0f, q)); p.round = q;
    return p;
}
Piece spark(KilnContext c, float t)
{
    Piece p;
    float4 r = own(c, 4u), h = own(c, 5u);
    float a = 6.2831853f * r.x, from = 0.05f + 1.7f * r.y, since = max(t - from, 0.0f), lasts = 0.6f + 0.9f * r.z, left = left_(from), all = bearings(c, a).x;
    float e = (1.0f - exp(-1.1f * since)) / 1.1f, out_ = (3.0f + 6.0f * r.w) * e, up = 0.6f + (3.0f + 5.5f * h.x) * since - 3.6f * since * since;
    float start = (Full - Opens * left) * all * lerp(0.35f, 0.95f, h.y);
    p.at = at(c, Middle + Goes * left, a, start + out_, max(up, 0.05f));
    p.way = float3(0.0f, 1.0f, 0.0f); p.turn = 0.0f; p.heat = 0.9f - 0.5f * saturate(since / lasts); p.size = 0.7f + 0.6f * h.z;
    p.alpha = t < from || since > lasts ? 0.0f : 1.0f; p.round = 0.0f;
    return p;
}
Piece burnt(KilnContext c, float t)
{
    Piece p;
    float4 r = own(c, 6u);
    float far = sqrt(((float)c.index + 0.4f) / max(c.user0.y, 1.0f)) * 0.86f, a = c.index * 2.399963f + 0.4f, from = comes(float2(sin(a), cos(a)) * far * Full);
    p.at = at(c, Middle, a, far * Full * bearings(c, a).x, 0.06f + 0.004f * (float)(c.index % 16u));
    p.way = float3(0.0f, 1.0f, 0.0f); p.turn = 6.2831853f * r.x; p.heat = 0.0f; p.size = 0.8f + 0.4f * r.y;
    p.alpha = smoothstep(from, from + 0.5f, t) * (1.0f - smoothstep(Cools + 0.4f, Cools + 2.6f, t)) * lerp(1.0f, 0.6f, far); p.round = r.z;
    return p;
}
Piece patch_(KilnContext c, float t, bool glows)
{
    Piece p;
    float4 r = own(c, 7u);
    float3 of = Patches[c.index % 6u];
    uint n = c.index / 6u;
    float in_ = glows ? 0.0f : of.z * sqrt(((float)n + 0.35f + 0.4f * r.x) / max(c.user0.y / 6.0f, 1.0f)) * 0.95f, w = (float)n * 2.399963f + r.y * 1.2f + (float)(c.index % 6u);
    float2 to = of.xy + float2(sin(w), cos(w)) * in_ - float2(0.0f, Middle);
    float r_ = length(to), a = atan2(to.x, to.y), all = bearings(c, a).x;
    float from = Tears - 0.9f + 0.5f * r.z, ends = lerp(Cools - 0.1f, Cools + 0.5f, r.w), on = smoothstep(from, from + 0.5f, t), off = 1.0f - smoothstep(ends - 0.5f, ends + (glows ? 0.7f : 0.0f), t);
    p.size = glows ? of.z : (n == 0u ? 3.0f : 1.6f + 0.9f * r.y) * (0.72f + 0.28f * on * off);         // of a flame: how wide its picture is; it is half as high
    p.at = at(c, Middle, a, r_, glows ? 0.3f : 0.0f);
    p.way = float3(0.0f, 1.0f, 0.0f); p.turn = glows ? 6.2831853f * r.x : 0.25f * (r.x - 0.5f);
    p.heat = glows ? 0.55f - 0.3f * smoothstep(Cools - 2.0f, Cools, t) : 0.0f; p.alpha = on * off * step(r_ / Full, all); p.round = r.z;       // none behind a wall
    return p;
}
// Where a flame turns its picture, and where the picture's top then points: upright from the ground, laid back before one who looks down on it (as in blaze.hlsl).
float3 faces(KilnContext c, float3 at, out float3 up)
{
    float3 v = c.cameraPosition - at; float flat_ = length(v.xz); float2 h = flat_ > 0.001f ? v.xz / flat_ : float2(0.0f, 1.0f);
    float back = min(0.72f * max(atan2(v.y, max(flat_, 0.001f)) - 0.14f, 0.0f), 1.0f);
    up = float3(-h.x * sin(back), cos(back), -h.y * sin(back));
    return float3(h.x * cos(back), sin(back), h.y * cos(back));
}
float stands(KilnContext c, float on)      // how high a flame's picture is, of its width
{
    return 0.5f * (c.index < 6u ? 1.15f : 0.85f) * (0.86f + 0.36f * own(c, 12u).x) * (0.16f + 0.84f * on);
}
Piece dust(KilnContext c, float t)
{
    Piece p;
    float4 r = own(c, 8u);
    float a = 2.0f * Pi * ((float)c.index + 0.8f * r.x) / max(c.user0.y, 1.0f), left = left_(t), all = bearings(c, a).x;
    p.at = at(c, Middle + Goes * left, a, (Full - Opens * left) * all + 0.35f + 0.9f * r.y, 0.3f + 0.25f * r.z);
    p.way = float3(0.0f, 1.0f, 0.0f); p.turn = 6.2831853f * r.z; p.heat = 0.0f; p.size = (0.7f + 0.6f * r.w) * lerp(0.7f, 1.2f, saturate(t));
    p.alpha = saturate(t * 6.0f) * (1.0f - smoothstep(0.9f, 1.9f, t)); p.round = saturate(t / 2.0f);
    return p;
}
Piece bed(KilnContext c, float t)
{
    Piece p;
    float4 r = own(c, 9u);
    float far = sqrt(((float)c.index + 0.5f) / max(c.user0.y, 1.0f)) * 0.84f, a = c.index * 2.399963f + 0.7f, from = comes(float2(sin(a), cos(a)) * far * Full), since = max(t - from, 0.0f);
    float mine = Tears + 0.15f + 0.25f * r.x, high = top(far, t);
    p.at = at(c, Middle, a, far * Full * bearings(c, a).x - 1.2f * exp(-5.0f * since) + 0.35f * since, 0.10f * high + 0.012f * (float)c.index);
    p.way = float3(0.0f, 1.0f, 0.0f); p.turn = 6.2831853f * r.z + (r.w - 0.5f) * 1.4f * t;
    p.size = lerp(0.7f, 1.0f, saturate(since * 4.0f)) * (0.85f + 0.3f * r.w) * lerp(1.1f, 0.8f, far);
    p.heat = 0.47f + 0.07f * sin(5.0f * t + 6.0f * r.x) - 0.06f * far - 0.40f * smoothstep(mine - 0.45f, mine + 0.05f, t);
    p.alpha = t < from ? 0.0f : saturate(since * 9.0f) * (1.0f - smoothstep(mine - 0.1f, mine + 0.35f, t)); p.round = 0.3f + 0.5f * r.y;
    return p;
}
Piece finger(KilnContext c, float t)
{
    Piece p;
    float4 r = own(c, 10u);
    float lasts = 0.34f + 0.2f * r.x, rounds = max(t, 0.0f) / lasts + r.y, q = frac(rounds);
    float4 h = own(c, 11u + (uint)rounds);
    float a = 2.0f * Pi * ((float)c.index + h.x) / max(c.user0.y, 1.0f), left = left_(t), all = bearings(c, a).x, front_ = (Full - Opens * left) * all, still = saturate(left * 4.0f);
    p.at = at(c, Middle + Goes * left, a, front_ - lerp(1.9f, 0.75f, q) + 0.15f * h.y, 0.35f + 0.55f * h.z * (1.0f - 0.3f * q));
    float3 right, ahead; ways(c, right, ahead);
    p.way = right * sin(a) + ahead * cos(a) + float3(0.0f, 0.25f + 0.5f * h.w, 0.0f);
    p.turn = 0.0f; p.size = lerp(1.5f, 2.6f, h.y) * lerp(0.75f, 1.0f, still) * lerp(0.6f, 1.0f, saturate(t * 4.0f));
    p.heat = 0.72f - 0.3f * q; p.alpha = sin(Pi * q) * saturate(t * 10.0f) * (1.0f - smoothstep(Tears - 0.3f, Tears + 0.35f, t)); p.round = 0.15f + 0.4f * q;
    return p;
}
Piece piece(KilnContext c, float t)
{
    uint kind = what(c);
    Goes = min(Walks, Opens * lies(c, 0u).x);
    if (kind == 0u) return front(c, t);
    if (kind == 1u) return billow(c, t, false);
    if (kind == 2u) return billow(c, t, true);
    if (kind == 3u) return smoke(c, t);
    if (kind == 4u) return spark(c, t);
    if (kind == 5u) return burnt(c, t);
    if (kind == 8u) return dust(c, t);
    if (kind == 9u) return bed(c, t);
    if (kind == 10u) return finger(c, t);
    return patch_(c, t, kind == 7u);
}
float ends(uint kind) { return kind == 3u ? 3.8f : kind == 5u ? Cools + 2.6f : kind == 6u || kind == 7u ? Cools + 1.2f : Gone + 0.3f; }

// A piece lives as long as its layer. `aux` counts the seconds since the breath began; age and life only say which picture of its strip is drawn.
void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = 0.0f; s.age = 0.0f; s.life = 1000.0f;
    s.velocity = float3(0.0f, 0.0f, 0.0f);
}
void flow(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    s.aux += c.dt;
    float t = s.aux;
    if (c.numbers0.x < 0.0f) { if (s.spin < 0.5f) s.spin = 1.0f; else s.spin += c.dt; if (s.spin > 1.5f) { s.alive = false; return; } }        // broken off
    if (t > ends(kind)) { s.alive = false; return; }
    Piece p = piece(c, t);
    if (kind == 4u) { Piece b = piece(c, t - 0.01f); s.velocity = (p.at - b.at) / 0.01f; s.position = p.at; }
    else { s.velocity = float3(0.0f, 0.0f, 0.0f); s.position = p.at; }
    if (kind == 6u) {
        // One of the sheet's fires, from a moment of its own and at a speed of its own; its foot stands a hand's breadth in the ground.
        float4 q = own(c, 12u);
        float each = max(c.user1.x, 1.0f), first = c.index < 6u ? floor(q.y * 1.99f) : floor(q.y * 2.99f);
        float3 up, way = faces(c, p.at, up);
        s.position = p.at + up * 0.45f * p.size * c.user0.w * c.scale * stands(c, p.alpha);
        s.velocity = way * 0.0001f;
        s.life = 1000.0f; s.age = (first * each + min(fmod(q.z * each + t * 24.0f * (0.88f + 0.24f * q.w), each), each - 0.01f)) / 24.0f;
        return;
    }
    if (kind == 2u) { s.age = t + 0.61f * (float)(c.index % 16u); s.life = 1000.0f; }     // their flames run on
    else { s.life = 1000.0f; s.age = 1000.0f * clamp(p.round, 0.0f, 0.98f); }
}

// Smoke, dark red, orange, yellow, nearly white: the colours of her other fire.
float3 heat(float q)
{
    q = saturate(q);
    float3 a = float3(0.030f, 0.014f, 0.010f), b = float3(0.42f, 0.032f, 0.006f), d = float3(1.9f, 0.23f, 0.018f), e = float3(3.0f, 0.78f, 0.07f), f = float3(3.6f, 1.9f, 0.55f);
    return q < 0.25f ? lerp(a, b, q * 4.0f) : q < 0.5f ? lerp(b, d, q * 4.0f - 1.0f) : q < 0.75f ? lerp(d, e, q * 4.0f - 2.0f) : lerp(e, f, q * 4.0f - 3.0f);
}
void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    float t = s.aux;
    Piece p = piece(c, t);
    l.scale *= p.size * c.user0.w;
    if (kind == 6u) { l.scale.y *= stands(c, p.alpha); l.alpha *= smoothstep(0.02f, 0.3f, p.alpha); }
    else l.alpha *= p.alpha;
    if (c.numbers0.x < 0.0f && s.spin > 0.5f) l.alpha *= saturate(1.0f - 2.0f * (s.spin - 1.0f));
    bool burns = kind < 3u || kind == 4u || kind == 7u || kind > 8u;
    if (burns) l.color *= heat(p.heat) * c.user0.z;
    // What rolls over the ground turns the way one sees it roll: from the left of the picture to the right, or the other way.
    float3 across = cross(c.cameraUp, c.cameraForward);
    float side = dot(p.way, across);
    if (kind == 0u) l.roll = p.turn * lerp(-1.0f, 1.0f, step(0.0f, side)) * saturate(abs(side) * 1.6f) + 6.2831853f * own(c, 0u).z;
    else if (kind == 1u) l.roll = p.turn + side * p.round * -1.4f;
    else if (kind == 2u) l.roll = -0.42f * side;                                                       // flames lean outwards
    else if (kind == 10u) { float x = side, y = dot(p.way, c.cameraUp); l.roll = x * x + y * y > 0.0001f ? atan2(-x, y) : 0.0f; l.scale.y *= 0.55f + 0.75f * saturate(sqrt(x * x + y * y)); }     // along its way, shorter where it comes towards the eye
    else if (kind != 4u && kind != 6u) l.roll = p.turn;

    // Nothing of it hangs right before the eye: whoever stands in it sees fire round them, and the way out.
    float eye = distance(s.position, c.cameraPosition);
    if (kind == 6u) l.alpha *= smoothstep(0.4f, 1.6f, eye);
    else if (kind != 5u && kind != 4u) l.alpha *= smoothstep(0.6f, 3.6f, eye - 0.25f * l.scale.x);

    float away = c.numbers0.x > 0.5f ? 200.0f : distance(c.cameraPosition, c.origin), half_ = 1.0f - smoothstep(72.0f, 88.0f, away), none = 1.0f - smoothstep(153.0f, 187.0f, away);
    bool odd = (c.index & 1u) == 1u;
    if (!carries(c)) l.alpha *= odd ? half_ : none;
    else if (odd) l.alpha *= none;
    else l.scale *= 1.0f + 0.35f * (1.0f - none);
    if (l.alpha <= 0.004f) l.visible = false;
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
