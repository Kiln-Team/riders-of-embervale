// The tracks of the wild leopard (blocks/leopard.vfx.json; the pictures: art/kit/tracks.py). One effect is one stride. leopard-tracks: its four prints. leopard-cold, over one stride in a few: a glint of frost here and
// there, and a little cold breath.
// The effect lies in the middle of the stride as the ground does there, and its forward is the way she walked. Nothing here comes or goes: a stride looks the same however often it is laid anew, and it lies for as
// long as the effect is there. So the block's lifetime says nothing of how long.
//
//   number0..3     how much higher the ground lies under each print than the effect's plane, metres: right front, right hind, left front, left hind
//   number4        how fresh the stride is: 0 at the far end of the line, 1 where it stops
//   number5        any number, 0 to 1: no two strides look the same
//
//   user0.x  what: 0 a print, 1 a glint, 2 breath      user0.y  how large, metres      user0.z  metres it lies over the ground
#include "kiln_hooks.hlsl"

static const float Pi = 3.14159265f;
static const float Fps = 24.0f;             // the block's flipbook says the same
// Where the four stand: to the right, ahead. A walking cat sets its hind foot just before where its front foot stood.
static const float2 Stands[4] = { float2(0.17f, 0.20f), float2(0.20f, 0.56f), float2(-0.17f, -0.60f), float2(-0.20f, -0.24f) };

float4 mixes(uint seed)                     // as in blaze.hlsl
{
    uint4 h = seed + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}
uint what(KilnContext c) { return (uint)(c.user0.x + 0.5f); }
float4 own(KilnContext c) { return mixes((uint)(c.numbers1.y * 65536.0f) + c.index * 7919u + what(c) * 104729u); }
float over(KilnContext c, uint i) { return i == 0u ? c.numbers0.x : i == 1u ? c.numbers0.y : i == 2u ? c.numbers0.z : c.numbers0.w; }

// Ground is never as even as four looks know it, and far off the game draws it coarser than it is. So a print is drawn as if it lay higher, but moved straight towards the eye and as much smaller: nobody sees it hang.
// The farther off, the higher.
float nearer(KilnContext c, float3 at)
{
    float3 to = c.cameraPosition - at; float high = 0.10f + 0.008f * min(length(to), 40.0f);
    return to.y > 0.0f ? 1.0f - clamp(high / max(to.y, 0.01f), 0.0f, 0.35f) : 1.0f;
}

float3 place(KilnContext c, out float turn)  // in the world, on the ground
{
    float4 r = own(c); uint i = c.index & 3u; float2 p = Stands[i]; turn = 0.0f;
    if (what(c) == 0u) { p += (r.xy - 0.5f) * float2(0.05f, 0.09f); turn = (i < 2u ? 0.10f : -0.10f) + (r.z - 0.5f) * 0.22f; }     // her toes point a little outwards
    else if (what(c) == 1u) p += (r.xy + r.zw - 1.0f) * float2(0.42f, 0.75f);
    else p = float2((r.x - 0.5f) * 0.6f, (r.y - 0.5f) * 2.0f);
    float3 at = c.origin + kiln_rotate(c.rotation, float3(p.x, over(c, i) + c.user0.z, p.y));
    if (what(c) == 1u && (c.index & 1u) == 1u) at.y += 0.12f + 0.5f * r.z;      // every other one hangs in the air over them: where grass stands it hides what lies on the ground
    return at;
}

// roll is the clock here: Kiln turns it on by one a second. The age belongs to the picture, or to nothing.
void tracks_spawn(inout KilnSprite s, KilnContext c) { s.life = 3600.0f; s.velocity = float3(0.0f, 0.0f, 0.0f); s.spin = 1.0f; s.roll = 40.0f * own(c).w; }

static const float Breathes = 5.0f;          // seconds from one breath to the next

void tracks_update(inout KilnSprite s, KilnContext c)
{
    float turn; float3 at = place(c, turn); float4 r = own(c); uint kind = what(c);
    if (kind == 2u) {
        // It lies low, rises to the knee and is carried a little.
        float t = frac(s.roll / Breathes); at.y += 0.55f * t; at.xz += (r.zw - 0.5f) * 0.5f * t;
        s.position = at; s.age = (floor(r.x * 16.0f) + 0.5f) / Fps;
        return;
    }
    s.position = kind == 0u ? lerp(c.cameraPosition, at, nearer(c, at)) : at;
    s.age = kind == 0u ? (((c.index & 1u) * 4.0f) + (c.index < 2u ? 2.0f : 0.0f) + floor(r.w * 2.0f) + 0.5f) / Fps : 0.01f;
}

void tracks_draw(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float turn; float3 at = place(c, turn); float4 r = own(c); uint kind = what(c); float fresh = saturate(c.numbers1.x), t = s.roll, far = length(c.cameraPosition - at);
    l.roll = turn;
    if (kind == 0u) {
        // Old ones have fallen in a little; and what one can no longer make out goes softly.
        // From far off one looks along the ground, and a print is a line as thin as a hair: it grows a little with the distance, so the steps run together into one line. Before one's feet it is as large as her paw.
        l.scale = c.user0.y * (0.95f + 0.10f * r.x) * nearer(c, at) * (1.0f + 0.5f * smoothstep(6.0f, 20.0f, far));
        // And darker: near by the frost round it is bright and the paw dark, from far off they'd be one pale ribbon.
        l.color *= lerp(float3(1.0f, 1.0f, 1.0f), float3(0.47f, 0.46f, 0.47f), smoothstep(5.0f, 16.0f, far));
        l.alpha *= lerp(0.92f, 1.0f, fresh) * lerp(1.0f, 0.85f, smoothstep(5.0f, 16.0f, far)) * smoothstep(58.0f, 46.0f, far);
        return;
    }
    if (kind == 1u) {
        // Frost that catches the light for a moment, now this one and now that.
        float flash = pow(saturate(sin(t * (0.9f + 0.8f * r.x) + 6.3f * r.y)), 24.0f);
        l.scale = c.user0.y * (0.6f + 0.8f * r.z) * (0.4f + 0.6f * flash) * max(1.0f, far / 9.0f); l.roll = 6.28f * r.w;
        l.alpha *= flash * lerp(0.55f, 1.0f, fresh) * smoothstep(50.0f, 35.0f, far); l.visible = flash > 0.02f;
        return;
    }
    float b = frac(t / Breathes);
    l.scale = c.user0.y * (0.55f + 0.75f * b); l.roll = 6.28f * r.y + 0.5f * b;
    l.alpha *= smoothstep(0.0f, 0.25f, b) * smoothstep(1.0f, 0.45f, b) * lerp(0.55f, 1.0f, fresh) * smoothstep(1.5f, 4.0f, far) * smoothstep(50.0f, 35.0f, far);
}

#define KILN_SPAWN tracks_spawn
#define KILN_UPDATE tracks_update
#define KILN_DRAW tracks_draw
#include "kiln_hooks_main.hlsl"
