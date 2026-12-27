// The net of the Dragon Trap: what it throws up as it falls on her, as her left side of it gives, and as she tears loose (blocks/dragon-net.vfx.json).
// The net itself is a model that moves by its own clips; every place and second here was taken from it (net_places.hlsli, written by art/dragon/fx/net.py).
//
// The effect stands at her root on the ground, turned as she is. What the code tells it, once, as it starts:
//   number0   the falling net: 0 it falls on her, 1 it falls without her. As she tears loose: 0 her left side of it was gone and she tears loose, 1 the same but she is beaten, 2 beaten under the whole net
//   number1   seconds of the clip that are over already: what lies before them isn't shown
//   number2 to number4   how much higher the ground lies than at her root, in metres: 6 m ahead of her, at the post on her left, at the post on her right (NetLooks.Ground). 0: level
//
//   user0.x  what it is (below) + 64 if the effect stands at a core, so high over the ground, + 128 if it is for number0 = 0 alone, + 192 for all others, + 256 if it carries the look: such a one is drawn at every distance, a small thing only near by
//   user0.y  its places in net_places.hlsli: the first, and how many as hundredths. Below 0: as many again follow for each number0
//   user0.z  of 3: how broad for its length; of 6: how high for its width
//   user0.w  strewn round its place, metres
//   user1    how much of the place's own way it takes along, a speed of its own to any side, one upwards (m/s; of 6: so many metres its middle rises); and over how many seconds they come
//
//   what it is: 1 dust   2 a clod of earth   3 a piece of rope or a fibre   4 a spark   5 a light that stands   6 dust that rolls along the ground, low and broad, over what lies there
#include "kiln_hooks.hlsl"
#include "net_places.hlsli"

static const float Tau = 6.2831853f;
static const float Near = 70.0f, Far = 150.0f;      // from here on half of the small things are gone, and from here on all of them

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
uint where_(KilnContext c) { return ((uint)(c.user0.x + 0.5f) / 64u) % 4u; }
float over(KilnContext c) { return where_(c) == 1u ? 2.62f : 0.0f; }

// How much higher the ground lies than at her root, there (metres to her right and ahead of her): straight on through the three spots that were looked at. The posts stand 6.375 m to each side, 9.9 behind her.
float land(KilnContext c, float2 p)
{
    float ahead = c.numbers0.z, left = c.numbers0.w, right = c.numbers1.x; p = clamp(p, -14.0f, 14.0f);
    return p.x * (right - left) / 12.75f + (p.y > 0.0f ? p.y * ahead / 6.0f : -p.y * (left + right) / 19.8f);
}
float bottom(KilnContext c, float3 position) { return c.origin.y + (land(c, kiln_rotate(float4(-c.rotation.xyz, c.rotation.w), position - c.origin).xz / c.scale) - over(c)) * c.scale; }

// Piece 0 belongs to the first place, piece 1 to the second, and so on round: with fewer pieces every place still has some.
uint2 place(KilnContext c)
{
    float said = abs(c.user0.y) + 0.001f; uint many = max((uint)(frac(said) * 100.0f), 1u);
    return Places[min((uint)said + c.index % many + (c.user0.y < 0.0f ? many * (uint)(c.numbers0.x + 0.5f) : 0u), Last)];
}

void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s);
    float4 r = mixes(asuint(s.aux) + c.index * 7919u), h = mixes(asuint(s.aux) + c.index * 104729u + 17u);
    uint2 p = place(c); uint kind = what(c);
    float hard = (float)(p.y >> 28) * 0.1f, wait = (float)(p.y & 4095u) * 0.002f + c.user1.w * r.x - c.numbers0.y, a = (float)((p.y >> 12) & 63u) / 64.0f * Tau, b = Tau * r.y;
    if (hard < 0.05f || wait < -0.03f || (where_(c) == 2u && c.numbers0.x > 0.5f) || (where_(c) == 3u && c.numbers0.x < 0.5f)) { s.alive = false; return; }
    float3 at = float3((float)(p.x & 2047u) / 51.0f - 20.0f, (float)(p.x >> 22) * 0.01f, (float)((p.x >> 11) & 2047u) / 51.0f - 24.0f);
    float3 way = float3(sin(a), 0.0f, cos(a)) * ((float)((p.y >> 18) & 31u) * 0.5f) + float3(0.0f, (float)((p.y >> 23) & 31u) * 0.5f - 4.0f, 0.0f), side = float3(sin(b), 0.0f, cos(b));
    float3 off = side * c.user0.w * sqrt(r.z);
    if (at.y > 0.5f) off.y = c.user0.w * 0.5f * (h.x - 0.5f);                         // in the air and on her it is strewn up and down as well
    off.y += land(c, (at + off).xz) * (at.y > 6.0f ? 1.0f : saturate(1.2f - 0.4f * at.y));     // what is on the ground lies on the slope, a post stands on it; high up on her it is where she is
    s.position = c.origin + kiln_rotate(c.rotation, at + off) * c.scale;
    s.velocity = (kiln_rotate(c.rotation, way * c.user1.x * (0.6f + 0.8f * h.y) + side * c.user1.y * (0.35f + 0.65f * r.w)) + float3(0.0f, c.user1.z * (0.45f + 0.55f * h.z), 0.0f)) * lerp(0.6f, 1.0f, hard) * c.scale;
    if (kind == 6u) s.velocity.y = 0.0f;
    s.age = -max(wait, 0.0f);
    if (kind == 2u) { s.age -= 0.02f * r.w; s.roll = Tau * h.w; }
}

void flow(inout KilnSprite s, KilnContext c)
{
    if (s.age < 0.0f) { s.position -= s.velocity * c.dt; return; }                     // not yet: it stays where it will come from
    uint kind = what(c);
    float down = kind == 1u ? -0.35f : kind == 5u || kind == 6u ? 0.0f : kind == 2u ? 15.0f : kind == 3u ? 8.0f : 11.0f, drag = kind == 1u || kind == 6u ? 2.3f : kind == 2u ? 0.25f : kind == 3u ? 1.3f : 0.8f;
    s.velocity.y -= down * c.dt * c.scale; s.velocity *= exp(-drag * c.dt);
    float floor_ = bottom(c, s.position) + (kind == 2u ? 0.05f : 0.03f) * c.scale;
    if (kind == 6u) { s.position.y = floor_ + (0.3f + c.user1.z * (1.0f - exp(-0.9f * s.age)) * (0.6f + 0.8f * frac(s.aux * 61.0f))) * c.scale; return; }
    if (kind == 1u) s.position.y = max(s.position.y, floor_);
    if (kind != 1u && kind != 5u && s.position.y < floor_ && s.velocity.y < 0.0f) {
        if (kind == 4u) { s.velocity = float3(s.velocity.x * 0.5f, -s.velocity.y * 0.35f, s.velocity.z * 0.5f); s.position.y = floor_; return; }
        s.position.y = floor_; s.velocity = float3(s.velocity.x * 0.35f, kind == 2u && s.velocity.y < -2.0f ? -s.velocity.y * 0.22f : 0.0f, s.velocity.z * 0.35f);
        if (kind == 2u && s.velocity.y == 0.0f) s.spin = 0.0f;
    }
}

// Lays a piece along a way, as the camera sees it: its two ends are where those of the way are in the picture, also when it runs towards the camera.
void lies(inout KilnLook l, KilnContext c, float3 middle, float3 way, float wide)
{
    float3 right = cross(c.cameraUp, c.cameraForward), to = middle - c.cameraPosition, a = to - way * 0.5f, b = to + way * 0.5f;
    float far = max(dot(to, c.cameraForward), 0.01f), da = max(dot(a, c.cameraForward), 0.4f * far), db = max(dot(b, c.cameraForward), 0.4f * far);
    float2 d = (float2(dot(b, right), dot(b, c.cameraUp)) / db - float2(dot(a, right), dot(a, c.cameraUp)) / da) * far;
    l.roll = dot(d, d) > 0.000001f ? atan2(-d.x, d.y) : 0.0f;
    l.scale = float3(wide, max(length(d), wide), wide);
}

void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    if (s.age < 0.0f) { l.visible = false; return; }
    uint kind = what(c);
    float4 r = mixes(asuint(s.aux) + c.index * 7919u), h = mixes(asuint(s.aux) + c.index * 31337u + 5u);
    float away = distance(c.cameraPosition, s.position), half_ = 1.0f - smoothstep(Near * 0.9f, Near * 1.1f, away), none = 1.0f - smoothstep(Far * 0.9f, Far * 1.1f, away);
    if (kind == 3u) {
        // It turns over as it flies, slower and slower, and lies flat once it is down.
        float up = saturate((s.position.y - bottom(c, s.position)) * 1.5f - 0.05f), turned = (3.0f + 9.0f * h.x) * (1.0f - exp(-1.1f * s.age)) / 1.1f + Tau * h.y, a = Tau * h.z;
        float3 axis = float3(cos(a), 0.0f, sin(a)), way = float3(-sin(a), 0.0f, cos(a)) * cos(turned) + float3(0.0f, sin(turned) * up, 0.0f) + axis * 0.35f;
        float size = l.scale.y * (0.55f + 0.9f * r.y * r.y);
        lies(l, c, s.position, normalize(way) * size, max(l.scale.x * c.user0.z, away * 0.0016f));        // never thinner than about a pixel, or it flickers
        l.color *= 0.75f + 0.5f * h.w;
    }
    else {
        float hard = (float)(place(c).y >> 28) * 0.1f;
        if (kind == 1u || kind == 6u) { l.scale *= (0.7f + 0.6f * r.z) * hard; l.alpha *= lerp(0.6f, 1.0f, saturate(hard)); }
        if (kind == 6u) {
            // The picture has one outline. A quarter turn, two or three of it, and it still lies flat: four outlines.
            uint turned = (uint)(h.x * 3.999f); l.scale.y *= c.user0.z; l.roll += 0.25f * Tau * (float)turned;
            if (turned % 2u == 1u) l.scale.xy = l.scale.yx;
            l.alpha *= smoothstep(1.0f, 5.0f, away) * (1.0f - 0.6f * smoothstep(8.0f, 12.5f, distance(s.position.xz, c.origin.xz) / c.scale));       // whoever stands in it still sees, and their feet are seen
        }
        else if (kind == 2u) l.scale *= (0.5f + r.z * r.z) * hard;
        else if (kind == 4u) l.scale.xy *= 0.7f + 0.6f * r.z;
    }
    if (!carries(c)) { l.alpha *= r.w > 0.5f ? half_ : none; l.scale *= saturate(away * 0.6f - 0.35f); }          // farther away there is less of it, and nothing small flies into somebody's eye
    if (l.alpha <= 0.004f) l.visible = false;
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
