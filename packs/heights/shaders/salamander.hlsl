// The fire salamander's own effects (blocks/salamander.vfx.json; the pictures: art/salamander/effects.py): the burning print of its foot, embers, the shell of hot air, the warm column, and the signs of its den.
// Every effect's up points out of the rock it lies on, its forward is the way the toes point (LiveHeat.Print, DenSigns.Add).
//
//   user0.x  what it is
//    0  lies on the rock                 user0.y metres it is drawn nearer to the eye    user0.z 1: only on level ground, 2: only on a wall      user0.w how much it breathes, 0 to 1
//                                        user1.x seconds a foot stands on it: only then it is drawn nearer, else it would lie over the toes      user1.yzw where it lies, metres from the effect's place
//    1  ember, let go                    user0.y how the air curls it, m/s²              user0.z how fast it rises, m/s²                          user0.w how much it flickers
//    2  thread of the shell              on a wall: along it, from behind the saddle to above the rider
//                                        user0.y times round it a second                 user0.z how far along it a second, metres                user0.w spark: 1
//                                        user1   the shell: half its width, height and length, and how high its middle is
//    3  carried up in the column         user0.y m/s                                     user0.z radians a second round it                        user0.w how far out, metres      user1.x how thin a thread is against its length
//    4  drop off a wet wall              user0.y m/s²                                      user0.z 0: only off a wall, 1: only over level ground     user1.yzw where it begins
#include "kiln_hooks.hlsl"

static const float Tau = 6.2831853f;
static const float Middle = 0.35f;            // the shell's middle lies so far ahead of the animal's: its tail reaches out of it

uint what(KilnContext c) { return (uint)(c.user0.x + 0.5f); }
float soft(float a, float b, float x) { x = saturate((x - a) / (b - a)); return x * x * (3.0f - 2.0f * x); }
float4 own(KilnSprite s)                      // four numbers of its own, 0 to 1, for as long as it lives
{
    uint4 h = asuint(s.aux) + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}
float4 even(KilnSprite s, KilnContext c)      // the same, but the first two spread evenly over all that live: no clumps, no gaps
{
    float4 r = own(s); float i = (float)c.index;
    return float4(frac(0.7548777f * i + 0.12f * r.x), frac(0.5698403f * i + 0.12f * r.y), r.zw);
}
float3 out_of(KilnContext c) { return kiln_rotate(c.rotation, float3(0.0f, 1.0f, 0.0f)); }

// Rock is never as even as the foot of a look, and far off the game draws it coarser. So what lies on it is drawn as if it lay higher, but straight towards the eye and as much smaller: nobody sees it hang.
float nearer(KilnContext c, float3 at, float age)
{
    float3 to = c.cameraPosition - at; float high = (c.user0.y + 0.006f * min(length(to), 40.0f)) * (c.user1.x > 0.0f ? lerp(0.22f, 1.0f, soft(c.user1.x, c.user1.x + 0.5f, age)) : 1.0f), over = dot(to, out_of(c));
    return over > 0.0f ? 1.0f - clamp(high / max(over, 0.01f), 0.0f, 0.35f) : 1.0f;
}
float3 place(KilnContext c) { return c.origin + kiln_rotate(c.rotation, c.user1.yzw); }
bool wrong_place(KilnContext c) { float up = out_of(c).y; return (c.user0.z > 0.5f && c.user0.z < 1.5f && up < 0.7f) || (c.user0.z > 1.5f && up >= 0.7f); }

// ---- the shell of hot air
float on_wall(KilnContext c) { return soft(0.80f, 0.45f, out_of(c).y); }
float along(KilnContext c, float4 r, float age) { return frac(r.x + 0.34f * (0.7f + 0.6f * r.z) * age); }
float3 on_shell(KilnContext c, float4 r, float age, out float3 n)
{
    // On a wall hoops would stand out from the rock like wind. There the threads rise over the two of them, in arcs, and only on the open side.
    float b = 1.25f * (2.0f * r.y - 1.0f), s = lerp(-1.20f, 1.32f, along(c, r, age)); float3 half_ = float3(1.35f, 2.30f, 2.05f) * (0.96f + 0.07f * r.w), q = float3(sin(b) * cos(s), cos(b) * cos(s), sin(s));
    float3 wall = q * half_ + float3(0.0f, 0.25f, 0.30f), out_ = q / half_; float k = on_wall(c);
    float u = -1.0f + 2.0f * frac(r.x + c.user0.z * (0.7f + 0.6f * r.z) * age / (2.0f * c.user1.z));
    float turn = Tau * (r.y + c.user0.y * (0.7f + 0.6f * r.w) * age) + 1.1f * u, wide = sqrt(max(1.0f - u * u, 0.0f)) * (c.user0.w > 0.5f ? 0.92f + 0.16f * r.w : 0.96f + 0.05f * r.w);
    float3 p = float3(cos(turn) * wide, sin(turn) * wide, u);
    n = normalize(kiln_rotate(c.rotation, lerp(p / c.user1.xyz, out_, k)));
    return c.origin + kiln_rotate(c.rotation, lerp(p * c.user1.xyz + float3(0.0f, c.user1.w, Middle), wall, k));
}
float at_ends(KilnContext c, float4 r, float age) { float k = frac(r.x + c.user0.z * (0.7f + 0.6f * r.z) * age / (2.0f * c.user1.z)); k = lerp(k, along(c, r, age), step(0.5f, on_wall(c))); return soft(0.0f, 0.16f, k) * soft(1.0f, 0.84f, k); }

// ---- the warm column
float3 in_column(KilnContext c, float4 r, float age)
{
    float high = c.user0.y * age * (0.75f + 0.5f * r.z), turn = Tau * r.x + c.user0.z * (0.7f + 0.6f * r.w) * age, far = c.user0.w * sqrt(0.04f + 0.96f * r.y) * (0.55f + 0.45f * soft(0.0f, 14.0f, high));
    return c.origin + float3(cos(turn) * far, 0.2f + high, sin(turn) * far) + 0.5f * float3(sin(age * 1.7f + 9.0f * r.w), 0.0f, cos(age * 1.4f + 7.0f * r.z));
}

void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = asfloat(0x3f800000u | (uint)(kiln_random(s) * 8388607.0f));
    uint kind = what(c); float3 n;
    if (kind == 0u) { s.velocity = float3(0.0f, 0.0f, 0.0f); if (wrong_place(c)) s.alive = false; }
    else if (kind == 2u) s.position = on_shell(c, even(s, c), 0.0f, n);
    else if (kind == 3u) s.position = in_column(c, even(s, c), 0.0f);
    else if (kind == 4u) { if ((out_of(c).y >= 0.7f) != (c.user0.z > 0.5f)) s.alive = false; s.position += kiln_rotate(c.rotation, c.user1.yzw); }
}

void moves(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c); float4 r = even(s, c); float3 n;
    if (kind == 0u) { if (wrong_place(c)) s.alive = false; float3 at = place(c); s.position = lerp(c.cameraPosition, at, nearer(c, at, s.age)); s.velocity = float3(0.0f, 0.0f, 0.0f); }
    else if (kind == 1u) s.velocity += (kiln_curl(s.position * 1.3f, s.age) * c.user0.y + float3(0.0f, c.user0.z, 0.0f) + 0.4f * c.wind) * c.dt;
    else if (kind == 2u) {
        float3 a = on_shell(c, r, s.age, n), b = on_shell(c, r, s.age + 0.02f, n);
        s.position = a; s.velocity = clamp((b - a) / 0.02f, -30.0f, 30.0f);          // only for the way it points
    }
    else if (kind == 3u) { float3 a = in_column(c, r, s.age), b = in_column(c, r, s.age + 0.02f); s.position = a; s.velocity = (b - a) / 0.02f; }
    else if (kind == 4u) s.velocity.y -= c.user0.y * c.dt;
}

void look(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint kind = what(c); float4 r = even(s, c);
    if (kind == 0u) {
        l.scale *= nearer(c, place(c), s.age); l.roll = 0.0f;
        if (wrong_place(c)) l.visible = false;
        if (c.user0.w > 0.0f) {                                                      // coals breathe: slowly, never two alike
            float3 p = c.origin; float a = sin(s.age * 2.1f + dot(p, float3(1.3f, 2.1f, 1.7f))) * 0.6f + kiln_noise(float3(s.age * 3.1f, p.x + p.y, p.z)) * 0.7f;
            l.color *= 1.0f - c.user0.w * (0.5f - 0.5f * clamp(a, -1.0f, 1.0f));
        }
    }
    else if (kind == 1u) l.alpha *= 1.0f - c.user0.w * (0.5f + 0.5f * sin(s.age * (17.0f + 14.0f * r.x) + Tau * r.y));
    else if (kind == 2u) {
        // Hot air is seen where one looks along it: at the edge of the shell, hardly before the animal itself.
        float3 n; float3 p = on_shell(c, r, s.age, n), to = normalize(c.cameraPosition - p); float facing = dot(n, to), edge = 1.0f - abs(facing);
        l.alpha *= at_ends(c, r, s.age) * (c.user0.w > 0.5f ? 1.0f : lerp(0.10f, 1.0f, edge * edge) * lerp(0.30f, 1.0f, soft(-0.35f, 0.05f, facing))) * soft(1.2f, 2.6f, length(c.cameraPosition - p));
        l.scale *= 0.75f + 0.5f * r.z;
        l.scale.y *= lerp(1.0f, c.user0.w > 0.5f ? 1.0f : 0.62f, on_wall(c));                                  // short: it has to follow the arc
        if (c.user0.w < 0.5f) l.scale.x *= 0.55f;                                      // a thread is thin and long; those on the far side hardly show, or the two would cross like scratches
    }
    else if (kind == 3u) { l.scale *= 0.7f + 0.6f * r.z; if (c.user1.x > 0.0f) l.scale.x *= c.user1.x; }
}

#define KILN_SPAWN begin
#define KILN_UPDATE moves
#define KILN_DRAW look
#include "kiln_hooks_main.hlsl"
