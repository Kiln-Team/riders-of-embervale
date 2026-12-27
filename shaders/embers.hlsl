// Embers of the Flame that make the horse and take it away again.
//
//   user0.x  0 gather: from a wide ring low over the ground, in a curve, to the horse's outline, then up along it
//            1 scatter: the same way back, faster at the end
//            2 shed: off the horse's outline into the air (while it runs, when it falls)
//            3 rise: from the ground around a lying horse up to where it stands
//   user0.yzw radius of the ring, height of the back over the effect, half the length of the body
//   user1    how far the curve turns (radians), how low the stream runs (for rise: how much of the ring's middle stays empty, 0..1), swirl,
//            half the width of the body
#include "kiln_hooks.hlsl"

// Four numbers that stay the particle's own, out of the one it keeps. Hashed, not multiplied: products of one number hang together, and flames
// that ought to cover the horse stood in columns.
float4 own(KilnSprite s)
{
    uint4 h = asuint(s.aux) + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}

// A point in the outer hand's breadth of a standing horse: barrel and quarters, neck, head, legs, tail. Forward is the effect's +z.
float3 outline(float4 r, KilnContext c)
{
    float height = c.user0.z, reach = c.user0.w, half_ = c.user1.w;
    // Three more numbers of its own, for the thickness: no point lies on a line.
    float3 j = frac(float3(r.x * 91.7f, r.y * 57.3f, r.z * 73.9f)) * 2.0f - 1.0f;
    float a = 6.2831853f * r.y;
    if (r.z < 0.48f) {          // barrel and quarters: an egg lying down, fuller behind, more of it along the back
        float along = r.x * 2.0f - 1.0f;
        float thick = sqrt(saturate(1.0f - along * along * 0.86f)) * (1.04f - 0.10f * along);
        return float3(half_ * 1.15f * thick * cos(a), height * (0.79f + 0.205f * thick * sin(a)), along * reach * 0.86f) + j * 0.045f;
    }
    if (r.z < 0.66f) {          // neck: deep at the breast, narrow at the poll
        float up = r.x;
        float deep = lerp(0.36f, 0.15f, up);
        return float3(half_ * lerp(0.62f, 0.28f, up) * cos(a), height * lerp(0.92f, 1.26f, up) + deep * 0.55f * sin(a),
                      reach * lerp(0.72f, 1.24f, up) - deep * 0.7f * sin(a)) + j * 0.03f;
    }
    if (r.z < 0.74f)            // head
        return float3(half_ * 0.26f * cos(a), height * lerp(1.29f, 1.10f, r.x) + 0.09f * sin(a), reach * lerp(1.22f, 1.70f, r.x)) + j * 0.03f;
    if (r.z < 0.80f)            // tail
        return float3(0.05f * cos(a), height * lerp(0.92f, 0.34f, r.x), -reach * lerp(0.92f, 1.16f, r.x * (2.0f - r.x))) + j * 0.06f;
    float side = r.w < 0.5f ? -1.0f : 1.0f;     // legs, thick where they join
    float up = r.x * r.x * 0.4f + r.x * 0.6f;
    float thick = lerp(0.045f, 0.15f, up * up);
    bool fore = frac(r.y * 8.0f) < 0.5f;
    return float3(side * half_ * 0.62f + thick * cos(a), height * 0.66f * up, (fore ? 0.62f : -0.70f) * reach + thick * sin(a) - (fore ? 0.0f : 0.10f * sin(up * 3.1f))) + j * 0.02f;
}

void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s);
    if (c.user0.x > 1.5f) {
        float4 r = own(s);
        float3 body = outline(r, c);
        if (c.user0.x > 2.5f) {
            float ring = c.user0.y * sqrt(lerp(c.user1.y * c.user1.y, 1.0f, r.y));
            body = float3(cos(6.2831853f * r.x) * ring, 0.05f, sin(6.2831853f * r.x) * ring);
        }
        s.position = c.origin + kiln_rotate(c.rotation, body) * c.scale;
        float3 away = kiln_random_direction(s);
        s.velocity = (away * 0.35f + float3(0.0f, 0.65f, 0.0f)) * length(s.velocity);
    }
}

void flow(inout KilnSprite s, KilnContext c)
{
    float4 r = own(s);
    if (c.user0.x > 1.5f) {
        s.velocity += kiln_curl(s.position * 0.9f, s.age) * c.user1.z * c.dt;
        return;
    }
    float leave = c.t * (0.35f + 0.65f * c.t) * (0.80f + 0.4f * r.w);
    float t = c.user0.x > 0.5f ? 1.0f - saturate(leave) : c.t;     // the way back is the way in, slow to leave, not all at once
    float3 goal = outline(r, c);
    // Along the ground for the first half, then up the body, and the last sixth it stays there: for a blink the horse stands in embers.
    float run = saturate(t / 0.54f);
    float climb = saturate((t - 0.46f) / 0.38f);
    float in_ = run * run * (1.6f - 0.6f * run);
    float turn = (r.w - 0.35f) * c.user1.x * (1.0f - in_);
    float angle = 6.2831853f * r.y + turn;
    float ring = c.user0.y * (0.55f + 0.45f * r.x);
    float2 from = float2(cos(angle), sin(angle)) * ring;
    float2 foot = float2(goal.x, goal.z);
    float2 flat_ = lerp(from, foot, in_);
    float low = c.user1.y * (0.25f + r.z) * (1.0f + 0.7f * sin(t * 9.0f + r.w * 6.28f));
    float3 at = float3(flat_.x, lerp(max(low, 0.03f), goal.y, climb * climb * (3.0f - 2.0f * climb)), flat_.y);
    at += kiln_curl(at * 0.7f + r.w * 5.0f, s.age * 2.0f) * c.user1.z * (1.0f - climb) * saturate(t * 6.0f);
    float3 before = s.position - s.velocity * c.dt;     // Kiln has moved it by its velocity already
    s.position = c.origin + kiln_rotate(c.rotation, at) * c.scale;
    if (s.age > c.dt * 1.5f)
        s.velocity = (s.position - before) / max(c.dt, 0.001f);   // for sparks drawn along their way
    else
        s.velocity = float3(0.0f, 0.01f, 0.0f);
}

void glow(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float4 r = own(s);
    l.scale *= 0.55f + 0.9f * r.z * r.z;
    // Embers breathe: bright and dull by turns, each in its own time.
    float pulse = 0.72f + 0.28f * sin(s.age * (9.0f + 13.0f * r.x) + r.w * 6.28f);
    l.color *= pulse;
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW glow
#include "kiln_hooks_main.hlsl"
