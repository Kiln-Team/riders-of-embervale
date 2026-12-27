// What lies on burnt ground (blocks/dragon.vfx.json, dragon-burnt-edge; the pictures: art/dragon/fx/groundfire/burnt.py): coaly earth, singed and yellowed ground round it, ash, bare soil, and embers in the first seconds.
//
// The black itself, and that no grass stands in it, is the game's own mark (src/Dragon/Show/BurntSeen.cs). It has rays; these pieces lie over them, and none of them has any.
// The effect lies as the ground does and is as large as the mark is wide. Its forward is the way the mark is long.
//
//   number0        how many times as long as wide, 1 to 2.4; 10 more when it has just burnt: then embers glow in it; and 20 more as long as fire stands on it. Then only the singed rim is there: pieces are drawn far to near, and what
//                  lies on the ground before a flame would hide its foot. The rest comes as the fire goes, and goes if it burns again
//   number1..7     one for each of seven bearings, forward first: how much higher the ground lies there than the effect's own plane on three rings, at 0.55, 1 and 1.3 of the way to the end of the black. Each is
//                  0 to 255 in steps of 1/32 m, 128 is the plane; the first ring is the lowest byte. One less than its negative: another mark has burnt the ground there too, and no singed rim lies in the middle of what is black
//
//   user0.x  what: 0 burnt earth, 1 singed, 2 ash, 3 soil: the row of the sheet. 4 embers
//   user0.y  how many of them there can be      user0.z  how large, metres      user0.w  one for so many metres round the mark (singed) or so many square metres of it (the others)
//   user1.x  from the middle, of the way to the end of the black: from here      user1.y  to here      user1.z  and so many metres farther      user1.w  seconds after which it comes
#include "kiln_hooks.hlsl"

static const float Pi = 3.14159265f;
static const float Fps = 24.0f;             // the block's flipbook says the same
static const float Glows = 11.0f;           // seconds until the last ember is out

float4 mixes(uint seed)                     // as in blaze.hlsl
{
    uint4 h = seed + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}
uint what(KilnContext c) { return (uint)(c.user0.x + 0.5f); }
uint place(KilnContext c) { return asuint(c.origin.x) * 31u + asuint(c.origin.z); }
float4 own(KilnContext c) { return mixes(place(c) + c.index * 7919u + what(c) * 104729u); }
float4 more(KilnContext c) { return mixes(place(c) + c.index * 15485863u + what(c) * 1299709u + 17u); }
bool burns(KilnContext c) { return c.numbers0.x > 15.0f; }
bool fresh(KilnContext c) { return fmod(c.numbers0.x, 20.0f) > 5.0f; }
float2 ends(KilnContext c) { return c.scale * float2(1.0f, max(fmod(c.numbers0.x, 10.0f), 1.0f)); }        // of the black: to its sides, along it
float told(KilnContext c, uint i) { return i < 3u ? (i == 0u ? c.numbers0.y : i == 1u ? c.numbers0.z : c.numbers0.w) : (i == 3u ? c.numbers1.x : i == 4u ? c.numbers1.y : i == 5u ? c.numbers1.z : c.numbers1.w); }

bool taken(KilnContext c, uint i) { return told(c, i) < 0.0f; }
float spot(KilnContext c, uint i, float far)                // how much higher the ground is than the plane at this bearing, so far out
{
    float n = told(c, i); uint all = (uint)((n < 0.0f ? -n - 1.0f : n) + 0.5f);
    float3 up = (float3(all & 255u, (all >> 8) & 255u, (all >> 16) & 255u) - 128.0f) / 32.0f;
    return far < 0.55f ? up.x * far / 0.55f : far < 1.0f ? lerp(up.x, up.y, (far - 0.55f) / 0.45f) : lerp(up.y, up.z, saturate((far - 1.0f) / 0.3f));
}
// Ground is never as even as seven bearings know it, and what lies on it must not sink into a bump. So each piece is drawn as if it lay a hand's breadth higher, but moved straight towards the eye and as much smaller: nobody sees it hang.
static const float Over = 0.12f;
float nearer(KilnContext c, float3 at) { return 1.0f - clamp(Over / max(c.cameraPosition.y - at.y, 0.01f), 0.0f, 0.4f) * (c.cameraPosition.y > at.y ? 1.0f : 0.0f); }

float needs(KilnContext c)                  // how many this mark would need
{
    float2 e = ends(c);
    return (what(c) == 1u ? Pi * (e.x + e.y) : Pi * e.x * e.y) / max(c.user0.w, 0.1f);
}
float many(KilnContext c) { return min(needs(c), c.user0.y); }
float larger(KilnContext c)                 // a very large mark has no more pieces than there can be, but larger ones
{
    float over = max(needs(c) / c.user0.y, 1.0f);
    return what(c) == 4u ? 1.0f : min(what(c) == 1u ? over : sqrt(over), 2.2f);
}
float3 lies(KilnContext c, float4 r)        // in the effect's plane; y: over it
{
    float2 e = ends(c); float n = max(floor(many(c)), 1.0f), i = (float)c.index, way, far; float2 beside = float2(0.0f, 0.0f);
    if (what(c) == 4u) {                    // embers glow in small nests
        beside = (r.xy + r.zw - 1.0f) * 0.55f; n = max(ceil(n / 6.0f), 1.0f); i = floor(i / 6.0f);
        r = mixes(place(c) + (uint)i * 7919u + 416916u);
    }
    if (what(c) == 1u) { way = 2.0f * Pi * (i + 0.8f * r.x) / n + (float)what(c); far = lerp(c.user1.x, c.user1.y, r.y); }
    else { way = i * 2.399963f + 0.9f * r.x + (float)what(c); far = lerp(c.user1.x, c.user1.y, sqrt((i + r.y) / n)); }
    float2 at = float2(sin(way), cos(way)), p = at * e * far + at * c.user1.z * larger(c) * r.y + beside;
    float2 q = p / e; float x = frac(atan2(q.x, q.y + 0.00001f) / (2.0f * Pi) + 2.0f) * 7.0f, out_ = length(q); uint k = (uint)x % 7u;
    // One over the other in the order of the rows, a few centimetres off the ground.
    float over = what(c) == 4u ? 0.05f : 0.030f + 0.012f * c.user0.x + 0.010f * r.z;
    return float3(p.x, lerp(spot(c, k, out_), spot(c, (k + 1u) % 7u, out_), frac(x)) + over, p.y);
}

// aux: of an ember the seconds since the fire has gone; of all others how much of it is there.
void burnt_spawn(inout KilnSprite s, KilnContext c) { s.aux = what(c) == 4u || fresh(c) || burns(c) ? 0.0f : 1.0f; s.roll = 0.0f; s.spin = 1.0f; s.life = 8192.0f; s.velocity = float3(0.0f, 0.0f, 0.0f); }

void burnt_update(inout KilnSprite s, KilnContext c)
{
    float4 r = own(c); uint kind = what(c); float3 at = c.origin + kiln_rotate(c.rotation, lies(c, r));
    s.position = lerp(c.cameraPosition, at, nearer(c, at));
    bool waits = burns(c) && kind != 1u;
    if (kind == 4u) s.aux = waits ? 0.0f : s.aux + c.dt;
    else if (s.roll > c.user1.w * (0.7f + 0.6f * more(c).x)) s.aux = saturate(s.aux + (waits ? -c.dt / 0.4f : c.dt / (1.0f + 1.4f * r.y)));
    s.age = kind == 4u ? 0.01f : ((float)kind * 4.0f + min(floor(r.w * 4.0f), 3.0f) + 0.5f) / Fps;       // the age belongs to the picture; the time is in roll, which Kiln turns on by one a second
}

void burnt_draw(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float4 r = own(c), q = more(c); uint kind = what(c); float n = many(c);
    float there = saturate(n - (float)c.index);                     // the last one of a mark only as far as it is needed
    if (there <= 0.02f || kind == 4u && !fresh(c)) { l.visible = false; return; }
    if (kind == 4u) {
        float t = s.aux, out_ = Glows * (0.35f + 0.65f * q.y), left = 1.0f - saturate(t / out_), pulse = 0.72f + 0.28f * sin(t * (1.6f + 2.6f * q.z) + 6.3f * q.w);
        if (left <= 0.0f || burns(c)) { l.visible = false; return; }
        l.scale = c.user0.z * (0.4f + 1.2f * r.w * r.w) * nearer(c, c.origin + kiln_rotate(c.rotation, lies(c, r))); l.roll = 6.28f * q.x;
        l.color *= lerp(float3(0.55f, 0.07f, 0.015f), float3(1.0f, 1.0f, 1.0f), left) * pulse;
        l.alpha *= smoothstep(0.0f, 0.4f, t) * smoothstep(0.0f, 0.35f, left);
        return;
    }
    float3 p = lies(c, r); float2 e = ends(c); float size = c.user0.z * larger(c) * (0.72f + 0.56f * q.y);
    if (kind == 1u && taken(c, (uint)(frac(atan2(p.x / e.x, p.z / e.y) / (2.0f * Pi) + 2.0f) * 7.0f + 0.5f) % 7u)) { l.visible = false; return; }
    if (kind >= 2u) size = min(size, 0.9f * e.x);
    l.scale = size * nearer(c, c.origin + kiln_rotate(c.rotation, p));
    // The singed ones: their pictures' tops away from the fire, with a little to either side. The others lie any way.
    l.roll = kind == 1u ? atan2(p.x, p.z) + 0.7f * (q.z - 0.5f) : 6.2831853f * q.z;
    l.color *= 0.86f + 0.28f * q.w;
    l.alpha *= there * smoothstep(0.0f, 1.0f, s.aux);
}

#define KILN_SPAWN burnt_spawn
#define KILN_UPDATE burnt_update
#define KILN_DRAW burnt_draw
#include "kiln_hooks_main.hlsl"
