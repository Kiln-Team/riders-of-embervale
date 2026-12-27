// The stars of the Stolen Night, the dragon's own armor (blocks/dragon-night.vfx.json). The steady ones are painted on her wings; what is drawn here are the moments in which they do something.
//
// No joint with a slot carries the skin the stars are painted on. So a figure hangs on one slot, and six numbers say how the skin lies round it (src/Dragon/Show/NightStars.cs, tables: night_stars.hlsli).
// What the code tells a running effect:
//   number0        figure x 32 + how far her fire is, as DragonCharge says it: 0 to 1 until she can fire, 1 to 2 until all of it is there, on to 3. night-glint: figure x 32 + which star. night-wake: 0 to 1, how many
//   number1..6     how the skin lies. night-wake: number1 to number3 = the way she flies, metres a second in the world's axes
//   number7        0 while it is held; seconds since the fire came, or minus the seconds since it was broken off
//   size           how big she is, 1 as she is made. Everything lies by it: an effect on a slot is told no size by the game
// night-figure and night-moon live long and hang on her. When their numbers stand still for half a second she is gone or out of the picture, and they are not seen (as in held.hlsl);
// night-moon is told the seconds since it began in number0 for that.
//
//   user0.x  what it is                              user0.y                      user0.z
//    0 a star of a figure                            metres it lies before the wing, towards the camera: or half of it is in the skin
//    1 a line between two                            "                            1: only those to the missing star, 2: a dark one
//    2 rays of the brightest ones                    "                            1: of the missing one, 2: of a glint
//    3 the missing star                              "                            -
//    4 the shooting star                             "                            pieces of its tail, 0: its head
//    5 the moon behind the seat                      "                            -
//    6 a star left behind in the air, 7 a band there  strewn, metres               -
//    8 a glint on one star                           "                            -
//    9 a dark star: the painted one is hidden        "                            -
#include "kiln_hooks.hlsl"
#include "night_stars.hlsli"

static const float Ready = 0.5f, Full = 1.6f;                               // DragonCharge.Ready, .Full: seconds
static const float Between = 0.165f, Runs = 0.30f;                          // a figure begins so long after the last, and so long it takes from its first star to its last: the eighth is there just before Full

float4 mixes(uint seed)
{
    uint4 h = seed + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}

uint kind(KilnContext c) { return (uint)(c.user0.x + 0.5f); }
uint figure(KilnContext c) { return min((uint)(max(c.numbers0.x, 0.0f) / 32.0f), Figures - 1u); }
float told(KilnContext c) { return max(c.numbers0.x, 0.0f) - 32.0f * (float)figure(c); }
float held(KilnContext c) { float far = told(c); return far < 1.0f ? far * Ready : far < 2.0f ? lerp(Ready, Full, far - 1.0f) : Full + (far - 2.0f) * 0.5f; }

float3 unpack(uint v) { return (float3(v & 1023u, (v >> 10) & 1023u, (v >> 20) & 1023u) - 512.0f) / 511.0f; }
uint nth(uint f, uint i) { uint4 of = Of[f]; return of.x + min(i, of.y - 1u); }
// Star i of a figure, in the world.
float3 star(KilnContext c, uint f, uint i)
{
    uint n = nth(f, i);
    uint4 a = StarA[n], b = StarB[n];
    float4 middle = Middle[f];
    float3 p = middle.xyz + unpack(a.x) * middle.w;
    p += unpack(a.y) * c.numbers0.y + unpack(a.z) * c.numbers0.z + unpack(a.w) * c.numbers0.w;
    p += unpack(b.x) * c.numbers1.x + unpack(b.y) * c.numbers1.y + unpack(b.z) * c.numbers1.z;
    return c.origin + kiln_rotate(c.rotation, p * c.play.size);
}
uint about(uint f, uint i) { return StarB[nth(f, i)].w; }
float turn(uint about_) { return (float)(about_ & 255u) / 255.0f; }
float bright(uint about_) { return (float)((about_ >> 8) & 255u) / 255.0f; }
bool missing(uint about_) { return about_ >= (1u << 24); }
uint ranked(uint f, uint k) { return (Top[f] >> (8u * (k & 3u))) & 255u; }                          // the k-th brightest of a figure

float comes(uint f, uint about_) { return 0.04f + Between * (float)f + Runs * turn(about_); }        // seconds of holding after which a star lights up
// x how much of it is there, y its flash: as it lights up, when all of them burn, and when the fire comes
float2 burns(KilnContext c, uint f, uint about_)
{
    float t = held(c), from = comes(f, about_), on = smoothstep(from, from + 0.08f, t), ended = c.numbers1.w;
    float flash = on * exp(-7.0f * max(t - from - 0.05f, 0.0f)) + 0.8f * (t < Full ? 0.0f : exp(-5.0f * (t - Full)));
    if (ended > 0.0f) return float2(on * (1.0f - smoothstep(0.03f, 0.13f, ended)), 1.0f);            // with the jet all of them go dark at once
    if (ended < 0.0f) { float late = 0.35f * (1.0f - ((float)f + turn(about_)) / 8.0f); return float2(on * (1.0f - smoothstep(late, late + 0.15f, -ended)), 0.0f); }        // let go: from her body out to the tips again
    return float2(on, flash);
}

// After the jet the painted stars are dark as well: a patch of the wing's own blue lies before each of them, and they come back one after the other within three seconds.
float hides(KilnContext c, uint f, uint about_)
{
    float ended = c.numbers1.w, back = 0.7f + 1.8f * ((float)f + turn(about_)) / 8.0f;
    return ended <= 0.0f || held(c) < comes(f, about_) ? 0.0f : smoothstep(0.04f, 0.14f, ended) * (1.0f - smoothstep(back, back + 0.5f, ended));
}

// The two stars a line joins, the one that burns first before the other; and how far it has grown from there to the next.
uint2 joins(uint f, uint i)
{
    uint l = Line[Of[f].z + min(i, Of[f].w - 1u)], a = l & 255u, b = l >> 8;
    return turn(about(f, a)) <= turn(about(f, b)) ? uint2(a, b) : uint2(b, a);
}
float grown(KilnContext c, uint f, uint2 l) { float from = comes(f, about(f, l.x)), to = max(comes(f, about(f, l.y)), from + 0.05f); return saturate((held(c) - from) / (to - from)); }

float3 nearer(KilnContext c, float3 p) { float3 to = c.cameraPosition - p; float far = length(to); return p + to / max(far, 0.01f) * min(c.user0.y * c.play.size, 0.4f * far); }

// The way of the shooting star: 0 at her wrist, 1 at the tip of the first finger, and on from there.
float3 along(KilnContext c, uint f, float u)
{
    float x = clamp(u, 0.0f, 0.9999f) * (float)(WayPoints - 1u); uint i = (uint)x;
    float3 a = star(c, f, i), b = star(c, f, i + 1u);
    return lerp(a, b, u > 1.0f ? 1.0f + (u - 1.0f) * (float)(WayPoints - 1u) : frac(x));
}
float ran(KilnSprite s) { return pow(saturate(s.age / 0.35f), 1.25f) + max(s.age - 0.35f, 0.0f) * 2.6f; }

// The sickle in seventeen pieces: where, and how broad it is there.
float4 sickle(uint i) { float x = 0.4999f * (float)min(i, 16u); uint n = (uint)x; float4 a = Moon[n], b = Moon[n + 1u]; return lerp(a, b, frac(x)); }

void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s);
    uint k = kind(c);
    if (k != 6u && k != 7u) return;
    if (s.aux >= c.numbers0.x) { s.alive = false; return; }
    float3 way = float3(c.numbers0.y, c.numbers0.z, c.numbers0.w);
    float4 r = mixes(asuint(s.aux) + c.index * 7919u);
    s.position = c.origin - way * c.dt * r.x + (r.yzw - 0.5f) * 2.0f * c.user0.y * c.play.size;          // she flies a metre and more between two pictures: strewn over that way
    if (k == 7u) s.position -= way * 0.035f;                                                         // a piece is about 5 m long: none of it before the tip
    s.velocity = -way / max(length(way), 1.0f) * 0.2f;                                               // hardly any, but it says which way the band lies
}

// Does this one hang on her for long, and how many seconds have its numbers stood still? The seconds are the part behind the point of what the particle keeps, a mark of the numbers that before it.
bool hangs(KilnContext c) { uint k = kind(c); return k == 0u || k == 9u || k == 5u || (k == 1u && (c.user0.z < 0.5f || c.user0.z > 1.5f)) || (k == 2u && c.user0.z < 0.5f); }
float quiet(KilnSprite s) { return frac(s.aux) * 8.0f; }

void flow(inout KilnSprite s, KilnContext c)
{
    uint k = kind(c), f = figure(c);
    if (k == 6u || k == 7u) return;
    if (hangs(c)) {
        float mark = floor(1000.0f * frac(dot(c.numbers0, float4(7.31f, 311.7f, 419.2f, 233.9f)) + dot(c.numbers1, float4(371.9f, 541.3f, 173.7f, 97.1f))));
        if (mark != floor(s.aux)) s.aux = mark; else s.aux += min(c.dt, 0.05f) / 8.0f;
        if (quiet(s) > 5.0f) { s.alive = false; return; }
    }
    float3 p = c.origin;
    if (k == 0u || k == 9u) p = star(c, f, c.index);
    else if (k == 1u) { uint2 l = joins(f, c.index); float3 a = star(c, f, l.x); p = a + (star(c, f, l.y) - a) * 0.5f * (c.user0.z > 0.5f && c.user0.z < 1.5f ? 1.0f : grown(c, f, l)); }
    else if (k == 2u) p = star(c, f, c.user0.z > 1.5f ? (uint)(told(c) + 0.5f) : c.user0.z > 0.5f ? Lost : ranked(f, c.index / 2u));
    else if (k == 3u) p = star(c, f, Lost);
    else if (k == 4u) p = along(c, f, max(ran(s) - (c.user0.z < 0.5f ? 0.0f : 0.5f + (float)c.index) * 0.038f, 0.0f));
    else if (k == 5u) p = c.origin + kiln_rotate(c.rotation, sickle(c.index).xyz * c.play.size);
    else if (k == 8u) p = star(c, f, (uint)(told(c) + 0.5f));
    s.position = nearer(c, p);
    s.velocity = float3(0.0f, 0.0f, 0.0f);
}

// Lays a piece along a way, as the camera sees it: its two ends are where those of the way are in the picture, also when it runs towards the camera.
void lies(inout KilnLook l, KilnContext c, float3 middle, float3 way, float wide, float more)
{
    float3 right = cross(c.cameraUp, c.cameraForward), to = middle - c.cameraPosition, a = to - way * 0.5f, b = to + way * 0.5f;
    float far = max(dot(to, c.cameraForward), 0.01f), da = max(dot(a, c.cameraForward), 0.4f * far), db = max(dot(b, c.cameraForward), 0.4f * far);
    float2 d = (float2(dot(b, right), dot(b, c.cameraUp)) / db - float2(dot(a, right), dot(a, c.cameraUp)) / da) * far;
    l.roll = dot(d, d) > 0.000001f ? atan2(-d.x, d.y) : 0.0f;
    l.scale = float3(wide, length(d) + more, wide);
}

void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint k = kind(c), f = figure(c);
    if (hangs(c)) { l.alpha *= saturate((0.5f - quiet(s)) / 0.2f); if (l.alpha <= 0.0f) { l.visible = false; return; } }
    float away = distance(c.cameraPosition, s.position), least = away * 0.0036f;        // from the ground, with her high above, a star is still a point one sees
    float4 r = mixes(c.index * 7919u + f * 104729u);
    if (k == 0u) {
        uint a = about(f, c.index);
        if (c.index >= Of[f].y || missing(a)) { l.visible = false; return; }
        float2 b = burns(c, f, a);
        float still = 0.92f + 0.08f * sin(s.age * (5.0f + 4.0f * r.x) + 6.28f * r.y);
        l.scale = max(l.scale * lerp(0.6f, 1.0f, bright(a)) * (0.8f + 0.7f * b.y), least * lerp(0.8f, 1.6f, bright(a)));
        l.color *= still * (0.75f + 1.3f * b.y);
        l.alpha *= b.x;
    }
    else if (k == 1u) {
        uint2 of = joins(f, c.index);
        uint first = about(f, of.x), second = about(f, of.y);
        bool toLost = missing(first) || missing(second);
        if (c.index >= Of[f].w || toLost != (c.user0.z > 0.5f && c.user0.z < 1.5f) || c.play.count < 0.75f) { l.visible = false; return; }
        float3 way = star(c, f, of.y) - star(c, f, of.x);
        float wide = max(l.scale.x, away * 0.0016f), q = toLost ? 1.0f : grown(c, f, of);
        lies(l, c, s.position, way * q, wide, 0.0f);
        if (toLost) { l.alpha *= sin(3.14159f * saturate(s.age / s.life)); return; }
        if (c.user0.z > 1.5f) { l.alpha *= min(hides(c, f, first), hides(c, f, second)); if (l.alpha <= 0.004f) l.visible = false; return; }
        float2 lit = burns(c, f, first), next = burns(c, f, second);
        l.alpha *= q < 0.02f ? 0.0f : q < 1.0f ? lit.x : min(lit.x, max(next.x, 0.4f * lit.x));
        l.color *= 0.8f + 0.7f * max(lit.y, next.y);
    }
    else if (k == 2u) {
        bool upright = (c.index & 1u) == 0u;
        float2 b = float2(1.0f, 0.0f);
        if (c.user0.z < 0.5f) { uint a = about(f, ranked(f, c.index / 2u)); if (missing(a)) { l.visible = false; return; } b = burns(c, f, a); b.x *= 0.08f + 0.92f * saturate(b.y); }
        else { float q = saturate(s.age / s.life); b = float2(pow(sin(3.14159f * q), 2.0f), 0.6f); }
        float longer = max(l.scale.y, away * 0.012f) * (0.55f + 0.9f * b.y) ;
        l.scale = float3(longer * 0.07f, longer, longer);
        l.roll = upright ? 0.0f : 1.5707963f;
        l.alpha *= b.x;
    }
    else if (k == 3u) { float q = saturate(s.age / s.life), breath = pow(sin(3.14159f * pow(q, 0.8f)), 1.6f); l.scale = max(l.scale * lerp(0.3f, 1.0f, breath), least * 2.0f); l.alpha *= breath; }
    else if (k == 4u) {
        float u = ran(s), mine = u;
        if (c.user0.z > 0.5f) {
            float back = (0.5f + (float)c.index) / c.user0.z;
            mine = u - (0.5f + (float)c.index) * 0.038f;
            if (mine <= 0.0f) { l.visible = false; return; }
            lies(l, c, s.position, (along(c, f, mine + 0.001f) - along(c, f, max(mine - 0.05f, 0.0f))) * 3.0f, max(l.scale.x * lerp(1.0f, 0.3f, back), least), 0.05f);
            l.color *= lerp(float3(1.0f, 1.0f, 1.0f), float3(0.30f, 0.52f, 1.25f), saturate(back * 1.3f));      // white, blue at its end
            l.alpha *= pow(1.0f - back, 1.3f);
        } else l.scale = max(l.scale, least * 3.0f);
        l.alpha *= (1.0f - smoothstep(1.0f, 1.35f, mine)) * smoothstep(0.0f, 0.04f, u);
    }
    else if (k == 5u) {
        float broad = sickle(c.index).w;
        l.scale = l.scale * (broad * 2.2f + 0.26f);
        l.alpha *= lerp(0.35f, 1.0f, saturate(broad * 3.0f));
        l.alpha *= smoothstep(0.0f, 22.0f, s.age) * (1.0f - smoothstep(46.0f, 60.0f, s.age)) * (0.95f + 0.05f * sin(s.age * 0.8f + (float)c.index * 0.7f));
    }
    else if (k == 6u || k == 7u) {
        float q = saturate(s.age / s.life);
        float4 own = mixes(asuint(s.aux));
        if (k == 6u) {
            l.scale = max(l.scale * lerp(0.6f, 1.3f, own.x * own.x), least * lerp(0.8f, 1.6f, own.x));
            l.alpha *= smoothstep(0.0f, 0.06f, q) * (1.0f - smoothstep(0.90f, 1.0f, q)) * (0.8f + 0.2f * sin(s.age * (6.0f + 7.0f * own.y)));      // it stays, twinkles, and goes out
        } else {
            float speed = length(float3(c.numbers0.y, c.numbers0.z, c.numbers0.w));
            lies(l, c, s.position, s.velocity * 5.0f * max(speed * 0.075f, 0.6f), l.scale.x * lerp(1.0f, 2.2f, q), 0.1f);
            l.alpha *= smoothstep(0.0f, 0.03f, q) * (1.0f - q) * (1.0f - q);
        }
        // Whoever sits on her has the way ahead free: nothing of it right before the eye, and nothing in the middle of the picture near by. From the ground, far off, she is the middle of it.
        float3 to = (s.position - c.cameraPosition) / max(away, 0.01f);
        l.alpha *= smoothstep(2.5f, 5.0f, away) * max(smoothstep(24.0f, 40.0f, away), 1.0f - smoothstep(0.90f, 0.97f, dot(to, c.cameraForward)));
    }
    else if (k == 9u) {
        uint a = about(f, c.index);
        if (c.index >= Of[f].y || missing(a)) { l.visible = false; return; }
        l.scale = l.scale * lerp(0.7f, 1.0f, bright(a));
        l.alpha *= hides(c, f, a);
    }
    else if (k == 8u) { float q = saturate(s.age / s.life); l.scale = max(l.scale, least * 1.5f); l.alpha *= pow(sin(3.14159f * q), 1.5f); }
    if (l.alpha <= 0.004f) l.visible = false;
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
