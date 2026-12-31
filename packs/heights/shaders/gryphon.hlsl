// The gryphon's own effects (blocks/gryphon.vfx.json; the pictures: art/gryphon/effects.py): what the wind over its cliffs carries, the strike, and what breaks off a lip it catches. Its nest is a model.
//
//   user0.x  what it is
//    1  feather or speck in the wind     user0.y m/s up     user0.z radians a second round the middle     user0.w how far out at the most, metres
//                                        user1.x how far it swings, 0 to 1 (0: a speck, which glimmers)     user1.y its width for its height     user1.z how much it grows with the distance, so that it is seen from afar
//    2  ribbon of that wind              the same numbers, but user1.x how much its path waves, metres; it points the way it goes, and only its width grows with the distance
//    3  line off the tip of a wing       user0.y seconds until its head is there     user0.z seconds it stays     user0.w metres the lines of one tip lie apart
//    4  broken off a lip, let go         user0.y how steep at the most, degrees     user0.z how much goes back over the edge, 0 to 1     user0.w how far to both sides it starts, metres     user1.x how the air takes it, m/s2
//    5  feather knocked loose            user0.y how the air takes it, m/s2     user1.x, user1.y as in 1
//    6  the cuts of the talons           user0.y which foot, -1 or 1     user0.z seconds they take     user1.yzw where, metres
#include "kiln_hooks.hlsl"

static const float Tau = 6.2831853f;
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

// ---- the wind that goes up: a slow screw, wider the higher it gets, and nothing in it goes quite the same way
float3 rising(KilnContext c, float4 r, float age)
{
    float high = c.user0.y * c.play.speed * age * (0.75f + 0.5f * r.z), turn = Tau * r.x + c.user0.z * (0.7f + 0.6f * r.w) * age;
    float far = c.user0.w * c.scale * sqrt(0.05f + 0.95f * r.y) * (0.55f + 0.45f * soft(0.0f, 16.0f, high)), wave = c.user1.x;
    float3 p = float3(cos(turn) * far, high, sin(turn) * far);
    p += float3(sin(age * 1.7f + 9.0f * r.w), 0.6f * sin(age * 2.3f + 5.0f * r.y), cos(age * 1.4f + 7.0f * r.z)) * wave;
    return c.origin + p + c.wind * 0.35f * age;
}
float afar(KilnContext c, KilnSprite s) { return 1.0f + c.user1.z * saturate((length(c.cameraPosition - s.position) - 18.0f) / 70.0f); }
float swing(KilnSprite s, float4 r) { return s.age * 2.6f * (0.7f + 0.6f * r.y) + Tau * r.z; }

// ---- the strike. The effect stands where the talons hit, its forward is the way the gryphon came. The tips of its wings come down from behind and above, and close in front.
float3 tip(KilnContext c, float side, float lane, float u)      // u: 0 far behind, 1 in front
{
    float a = lerp(-2.30f, 0.95f, u);
    float3 p = float3((2.35f + 0.55f * u) * cos(a * 0.62f) + 0.25f, 0.55f + 2.9f * (1.0f - u) * (1.0f - u), 2.5f * sin(a) - 2.6f * (1.0f - u) * (1.0f - u));
    p.x *= side; p += float3(side, 0.35f, 0.0f) * lane * (0.35f + 0.65f * u);
    return c.origin + kiln_rotate(c.rotation, p * c.scale);
}
struct Line { float side; float lane; float at; };
Line line_of(KilnContext c, float4 r)
{
    uint i = c.index; Line l;
    l.side = (i & 1u) ? 1.0f : -1.0f; uint lane = (i >> 1) % 3u; l.lane = ((float)lane - 1.0f) * c.user0.w;
    l.at = ((float)((i >> 1) / 3u) + 0.5f) / 14.0f;             // fourteen pieces, one behind the other, make one line
    return l;
}

// ---- off the lip. The effect hangs on the sole of a foot, whose y points to the animal's side, and on a sole nothing else is sure. Without a foot (played by code, upright) its forward counts.
float2 ahead_of(KilnContext c)
{
    float3 y = kiln_rotate(c.rotation, float3(0.0f, 1.0f, 0.0f)), z = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f));
    float2 a = length(y.xz) > 0.5f ? float2(-y.z, y.x) : z.xz; float n = length(a);
    return n > 0.05f ? a / n : float2(0.0f, 1.0f);
}

void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = asfloat(0x3f800000u | (uint)(kiln_random(s) * 8388607.0f));
    uint kind = what(c); float4 r = even(s, c);
    if (kind == 6u) s.velocity = float3(0.0f, 0.0f, 0.0f);
    else if (kind == 1u || kind == 2u) s.position = rising(c, r, 0.0f);
    else if (kind == 3u) { Line l = line_of(c, r); s.position = tip(c, l.side, l.lane, l.at); if (l.at > 1.0f) s.alive = false; }
    else if (kind == 4u) {
        float speed = length(s.velocity), up = radians(kiln_random_range(s, -8.0f, c.user0.y)), a = kiln_random_range(s, -3.14159265f, 3.14159265f) * (1.0f - c.user0.z);
        float2 ahead = ahead_of(c), side = float2(-ahead.y, ahead.x), way = -ahead * cos(a) + side * sin(a);
        float2 from = side * kiln_random_range(s, -1.0f, 1.0f) * c.user0.w - ahead * kiln_random_range(s, 0.0f, 0.16f);
        s.position = c.origin + float3(from.x, kiln_random_range(s, -0.06f, 0.05f), from.y) * c.scale;
        s.velocity = float3(way.x * cos(up), sin(up), way.y * cos(up)) * speed;
    }
}

void moves(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c); float4 r = even(s, c);
    if (kind == 1u || kind == 2u) {
        float3 a = rising(c, r, s.age), b = rising(c, r, s.age + 0.03f);
        s.position = a; s.velocity = (b - a) / 0.03f;
    }
    else if (kind == 3u) {
        Line l = line_of(c, r); float u = l.at; float3 a = tip(c, l.side, l.lane, u - 0.02f), b = tip(c, l.side, l.lane, u + 0.02f);
        s.position = 0.5f * (a + b) + (b - a) * 0.8f * s.age; s.velocity = (b - a) / 0.04f;                       // only for the way it points; it drifts on a little
    }
    else if (kind == 4u) { if (c.user1.x > 0.0f) s.velocity += (kiln_curl(s.position * 1.1f, s.age) + 0.4f * c.wind) * c.user1.x * c.dt; }
    else if (kind == 5u) {
        float at = swing(s, r);
        s.velocity += (float3(cos(Tau * r.x), 0.0f, sin(Tau * r.x)) * cos(at) * 1.6f + 0.5f * c.wind + kiln_curl(s.position * 0.8f, s.age) * 0.6f) * c.user0.y * c.dt;
    }
    else if (kind == 6u) s.position = c.origin + kiln_rotate(c.rotation, c.user1.yzw * c.scale);
}

void look(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint kind = what(c); float4 r = even(s, c);
    if (kind == 1u || kind == 5u) {
        l.scale *= 0.72f + 0.56f * r.w;
        if (kind == 1u) l.scale *= afar(c, s);
        l.scale.x *= c.user1.y;
        if (c.user1.x > 0.0f) l.roll = c.user1.x * (1.05f * sin(swing(s, r)) + 0.45f * (r.x - 0.5f)) + (r.z < 0.35f ? Tau * r.x : 0.0f);   // it rocks as it is carried; one in three tumbles head over heel
        else l.color *= 0.62f + 0.38f * sin(s.age * (7.0f + 9.0f * r.x) + Tau * r.y);
    }
    else if (kind == 2u) {
        l.scale.x *= c.user1.y; l.scale *= (0.7f + 0.6f * r.z) * float3(afar(c, s), 1.0f, 1.0f);
        l.alpha *= soft(2.0f, 6.0f, length(c.cameraPosition - s.position));                                       // never right before the eye
    }
    else if (kind == 3u) {
        Line k = line_of(c, r); float since = s.age - k.at * c.user0.y;                                           // each piece shows once the tip has been there
        l.scale.x *= (k.lane == 0.0f ? 1.0f : 0.55f) * (0.35f + 0.65f * soft(0.0f, 0.35f, k.at) * soft(1.02f, 0.70f, k.at));
        l.alpha *= soft(0.0f, 0.03f, since) * soft(c.user0.z, 0.0f, since) * (k.lane == 0.0f ? 1.0f : 0.6f) * soft(0.0f, 0.30f, k.at);
        l.color *= 1.0f + 1.6f * soft(0.10f, 0.0f, since);
        float along = dot(normalize(s.velocity), normalize(c.cameraPosition - s.position)); float beside = sqrt(saturate(1.0f - along * along)); l.scale.y *= max(beside, 0.12f); l.alpha *= soft(0.15f, 0.75f, beside);   // seen from its end a line is short, and all its pieces lie over each other
        if (since < 0.0f) l.visible = false;
    }
    else if (kind == 4u) l.scale *= 0.55f + 0.9f * r.w * r.w;
    else if (kind == 6u) {                                                                                         // they are drawn, not shown: long at once, then thin
        float k = saturate(s.age / c.user0.z);
        l.scale.x *= c.user0.y * lerp(1.0f, 0.82f, k); l.scale.y *= lerp(0.45f, 1.0f, soft(0.0f, 0.35f, k));
    }
}

#define KILN_SPAWN begin
#define KILN_UPDATE moves
#define KILN_DRAW look
#include "kiln_hooks_main.hlsl"
