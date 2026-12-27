// Her rage, what lies over her and rises off her (blocks/dragon.vfx.json, "dragon-rage-heart" and those after it). The glow in her scales is her own second look (DragonGlow); here is the heart in her
// breast, the light that runs along her bones with each beat, what flies off her, her breath. What becomes of the ground: scorch.hlsl.
//
// Metres are those of the wild one (her size 0.75).
//   number0 how much of it. The light along a bone: number0 = floor(200 x how bright it stays) + seconds since the last strong beat (0 to 0.99); number1 how far from her breast it has come, metres;
//   number2..4 the middle of the bone's way, 5..7 its end, metres from the effect in the world's directions
//
//   user0.x  what it is               user0.y                 user0.z                 user0.w                 user1.x                user1.y              user1.z               user1.w
//    1 the heart                       up                      ahead                   how large at 1          towards the camera     how hot              -                     -
//    2 light along a bone              limb's half at 0, m     the same at the end     strands round it, 0: in it  metres from her breast  how hot          towards the camera    pieces of one strand; below 0: its side goes by z
//    4 rises off her                   half her width          half her height         half her length         how fast up            curl                 how hot               -
//    5 her breath over the ground      how fast                slows down              opens by, radians       lifts                  down                 -                     -
//    9 is drawn into her breast        from how far            turns                   -                       how hot                -                    -                     -
//   13 left on her way up              how fast it spreads     rises                   strewn, metres          how hot; 0: smoke      so many metres behind  -                 -
//   20 clouds over the place           how high                how far                 how thick               one's size           of how many          how hot              above 0: a sea of cloud, only seen from above
//   14 the red over her                metres away             its half, radians       high over her, radians  how hot                of how many          one's size by 1 m away  -
// 1: number1 how large it is (0: as made). 20: number0 how red the sky is, number1 how thick they are, number2 how high she is, number3 how hot she burns, number4 how wide a hole she has left in them, metres.
// 13: number1..3 how fast she flies, number4 how large it all is (0: as made), number5, 6 what the wind up there takes along, metres a second. 14 hangs round the camera, in small pieces, so that the game counts none of them as large; number1..3 the way to her
#include "rage.hlsli"

// ---- a bone's way: through its middle to its end, bent evenly
float3 way(KilnContext c, float u)
{
    float3 m = float3(c.numbers0.z, c.numbers0.w, c.numbers1.x), b = c.numbers1.yzw, k = 2.0f * m - 0.5f * b;
    return 2.0f * u * (1.0f - u) * k + u * u * b;
}
float long_(KilnContext c) { float3 m = float3(c.numbers0.z, c.numbers0.w, c.numbers1.x); return length(m) + length(c.numbers1.yzw - m); }
float3 strand(KilnContext c, float u, float j, float4 r)       // on her skin: a strand wanders round the limb as it runs along it
{
    float m = max(c.user0.w, 1.0f), half_ = lerp(c.user0.y, c.user0.z, u) * c.scale; float3 t = way(c, min(u + 0.03f, 1.0f)) - way(c, max(u - 0.03f, 0.0f)) + float3(0.0f, 0.0001f, 0.0f);
    if (dot(t, t) < 1e-10f) t = float3(0, 1, 0);
    t = normalize(t);
    float3 side = kiln_rotate(c.rotation, c.user1.w < 0.0f ? float3(0.0f, 0.0f, 1.0f) : float3(1.0f, 0.0f, 0.0f)); side -= t * dot(side, t);
    if (dot(side, side) < 1e-8f) side = cross(t, abs(t.y) < 0.9f ? float3(0, 1, 0) : float3(1, 0, 0));
    side = normalize(side); float3 up = cross(t, side);
    float a = Tau * j / m + 0.8f * sin(u * 2.3f * m + j * 7.3f) + 0.55f * sin(u * 17.0f + j * 3.7f) + 0.30f * sin(u * 41.0f + j * 11.0f) + 0.16f * sin(u * 97.0f + j * 5.0f);
    return c.origin + way(c, u) + (side * cos(a) + up * sin(a)) * half_;
}
float along(KilnSprite s, KilnContext c, float4 r) { float n = abs(c.user1.w); return frac((floor((float)c.index / max(c.user0.w, 1.0f)) + 0.35f + 0.3f * r.x) / n); }
float lights(KilnContext c, float u)                           // how bright it is there: what stays, and the beat that runs through it
{
    float n = floor(c.numbers0.x), quick = n >= 512.0f ? 1.0f : 0.0f, stays = (n - 512.0f * quick) / 200.0f, beat = frac(c.numbers0.x), d = c.user1.x + u * long_(c);
    // A wave: breast, throat and shoulders, the bones of her wings. While she winds herself up (quick, from 512 on) it runs back, from as far as the light still is into her breast.
    float goes = quick > 0.5f ? c.numbers0.y + 1.0f - beat * 2.2f * (c.numbers0.y + 1.0f) : beat * 10.0f, then = quick > 0.5f ? c.numbers0.y + 1.0f - (beat - 0.17f) * 2.2f * (c.numbers0.y + 1.0f) : (beat - 0.25f) * 10.0f;
    float a = (goes - d) / 1.1f, b = (then - d) / 0.9f; if (quick > 0.5f && beat < 0.17f) b = 9.0f;
    return (1.0f - soft(c.numbers0.y - 1.2f, c.numbers0.y, d)) * (0.30f * stays + 1.7f * sqrt(stays) * (exp(-a * a) + 0.5f * exp(-b * b)));
}

void begin(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c); s.aux = asfloat(0x3f800000u | (uint)(kiln_random(s) * 8388607.0f)); float4 r = own(s); float q = c.numbers0.x;
    float3 up = float3(0.0f, 1.0f, 0.0f);
    if (kind == 4u) {
        if (kiln_random(s) > q) { s.alive = false; return; }
        s.position = c.origin + kiln_rotate(c.rotation, kiln_random_direction(s) * c.user0.yzw * (0.75f + 0.3f * r.x)) * c.scale;
        s.velocity = up * c.user1.x * (0.3f + 0.9f * r.y) * c.scale;
    }
    else if (kind == 5u) {
        if (kiln_random(s) > q) { s.alive = false; return; }
        float a = (r.x + r.y - 1.0f) * c.user0.w; float3 z = ahead(c), x = float3(z.z, 0.0f, -z.x);
        s.position = c.origin + (x * (r.z - 0.5f) * 0.5f + up * 0.1f * r.w) * c.scale;
        s.velocity = (normalize(z * cos(a) + x * sin(a) - up * c.user1.y * r.z) * c.user0.y * (0.35f + 0.65f * r.w)) * c.scale;
    }
    else if (kind == 9u) { if (kiln_random(s) > q) s.alive = false; }
    else if (kind == 13u) {
        if (kiln_random(s) > q) { s.alive = false; return; }
        float3 v = c.numbers0.yzw; float big = c.numbers1.x > 0.0f ? c.numbers1.x : 1.0f; s.position = c.origin - v * (r.x / 60.0f) - v / max(length(v), 0.01f) * c.user1.y * big + kiln_random_direction(s) * c.user0.w * big * sqrt(r.y); s.velocity = kiln_random_direction(s) * c.user0.y * big * (0.4f + 0.6f * r.z) + up * c.user0.z + v * 0.04f + float3(c.numbers1.y, 0.0f, c.numbers1.z) * (0.5f + 0.5f * r.w);
    }
}

void flow(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c); float curl = 0.0f; float4 r = own(s); float3 up = float3(0.0f, 1.0f, 0.0f);
    if (kind == 1u) {
        float3 p = c.origin + kiln_rotate(c.rotation, float3(0.0f, c.user0.yz)) * c.scale, to = c.cameraPosition - p;
        s.position = p + to / max(length(to), 0.01f) * c.user1.x * c.scale * (c.numbers0.y > 0.0f ? c.numbers0.y : 1.0f); s.velocity = 0.0f;
    }
    else if (kind == 2u) {
        float u = along(s, c, r), j = (float)(c.index % max(1u, (uint)(c.user0.w + 0.5f))), e = 0.5f / abs(c.user1.w); float3 p, t;
        if (c.user0.w < 0.5f) { p = c.origin + way(c, u); t = up; }
        else { float3 a = strand(c, max(u - e, 0.0f), j, r), b = strand(c, min(u + e, 1.0f), j, r); p = 0.5f * (a + b); t = b - a; }
        float3 to = c.cameraPosition - p; s.position = p + to / max(length(to), 0.01f) * c.user1.z * c.scale; s.velocity = t;
    }
    else if (kind == 4u) { s.velocity *= exp(-0.5f * c.dt); s.velocity.y += 0.5f * c.dt; curl = c.user1.y; }
    else if (kind == 5u) { s.velocity *= exp(-c.user0.z * c.dt); s.velocity.y += c.user1.x * c.dt; curl = 1.2f; if (s.position.y < c.origin.y - 1.4f * c.scale) s.velocity.y = max(s.velocity.y, 0.0f); }
    else if (kind == 9u) {
        float3 n = normalize(float3(2.0f * r.x - 1.0f, 1.3f * r.y - 0.35f, 2.0f * r.z - 1.0f) + 0.001f), x = normalize(cross(n, up) + 0.001f); float u = c.t * c.t, k = 1.0f - u, w = c.user0.z * u;
        float3 to = n * cos(w) + x * sin(w), p = c.origin + to * c.user0.y * (0.6f + 0.6f * r.w) * k * c.scale; s.velocity = (p - s.position) / max(c.dt, 0.001f); s.position = p;
        if (s.age <= c.dt * 1.5f) s.velocity = -n;
    }
    else if (kind == 13u) { s.velocity = lerp(float3(c.numbers1.y, 0.0f, c.numbers1.z), s.velocity, exp(-0.8f * c.dt)); curl = 1.6f; }
    else if (kind == 14u) {                                    // strewn over that part of the sky, closest together over her; they come from there outwards
        float3 n = c.numbers0.yzw; n.y = 0.0f; n = n / max(length(n), 0.01f); float3 x = normalize(cross(up, n)); float a = 2.399963f * (float)c.index, d = c.user0.z * sqrt(((float)c.index + 0.5f) / c.user1.y), h = c.user0.w + 0.62f * d * sin(a) + 0.15f * d, w = 1.25f * d * cos(a);
        s.position = c.origin + (n * cos(h) * cos(w) + x * cos(h) * sin(w) + up * sin(h)) * c.user0.y; s.velocity = -n * 0.001f; s.roll = 6.283f * r.x;
    }
    else if (kind == 20u) {
        float a = 2.399963f * (float)c.index + r.x, d = c.user0.z * sqrt(((float)c.index + 0.5f) / c.user1.y); d = sqrt(d * d + c.numbers1.x * c.numbers1.x); s.position = c.origin + float3(sin(a) * d, c.user0.y + (r.y - 0.5f) * c.user0.w, cos(a) * d) + float3(1.4f, 0.0f, -0.8f) * s.age; s.velocity = 0.0f;
    }
    if (curl > 0.0f) s.velocity += kiln_curl(s.position * 0.75f + r.x * 2.0f, s.age) * curl * c.dt;        // asked for once: it is the dearest thing here
}

void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint kind = what(c); float4 r = own(s); float t = c.t, q = c.numbers0.x, blinks = kiln_noise(float3(s.age * 8.0f, r.y * 50.0f, 0.0f));
    if (kind != 1u && kind != 14u && kind != 20u) l.alpha *= soft(0.6f, 1.6f, length(c.cameraPosition - s.position));          // nothing flies into the camera
    if (kind == 1u) { q = clamp(q, 0.0f, 2.0f); l.alpha *= soft(0.0f, 0.3f, q); l.color *= heat(c.user1.y * (0.5f + 0.5f * saturate(q)) + 0.15f * saturate(q - 1.0f)) * (0.35f + 0.8f * q); l.scale = c.user0.w * c.scale * (0.6f + 0.4f * q) * (c.numbers0.y > 0.0f ? c.numbers0.y : 1.0f); }
    else if (kind == 2u) {
        float u = along(s, c, r), b = lights(c, u), end_ = soft(0.0f, 0.06f, u) * (1.0f - soft(0.86f, 1.0f, u));
        if (c.user0.w < 0.5f) { l.scale = lerp(c.user0.y, c.user0.z, u) * c.scale * (0.85f + 0.2f * min(b, 1.5f)); l.alpha *= saturate(b); l.color *= heat(c.user1.y + 0.14f * b) * min(b, 1.6f); }
        else {
            float j = (float)(c.index % (uint)(c.user0.w + 0.5f)), gap = soft(-0.45f, 0.1f, sin(u * 9.0f + j * 9.1f) * sin(u * 5.3f + j * 4.7f));
            l.scale.x *= (0.55f + 0.7f * r.y) * c.scale; l.scale.y = max(length(s.velocity) * 1.5f, l.scale.x); l.alpha *= saturate(b * 1.4f) * gap * end_; l.color *= heat(c.user1.y + 0.30f * b) * (0.35f + b);
        }
    }
    else if (kind == 4u) { l.color *= heat(c.user1.z + 0.15f * r.z - 0.55f * t) * (0.7f + 0.3f * blinks); l.scale *= 0.5f + 0.9f * r.w * r.w; l.scale.y = max(l.scale.x, l.scale.x * 0.6f + 0.03f * length(s.velocity)); }
    else if (kind == 13u) { if (c.numbers1.x > 0.0f) l.scale *= c.numbers1.x; if (c.user1.x > 0.0f) l.color *= heat(c.user1.x + 0.15f * r.z - 0.8f * t); }
    else if (kind == 14u) { float d = c.user0.z * sqrt(((float)c.index + 0.5f) / c.user1.y); l.color *= heat(c.user1.x); l.alpha *= soft(0.9f * d, 0.9f * d + 0.45f, 1.5f * saturate(q)) * (1.0f - 0.55f * d / c.user0.z) * (0.55f + 0.45f * r.y); l.scale = c.user0.y * c.user1.z * (0.8f + 0.5f * r.z); }
    else if (kind == 20u) {                                    // the red is on them straight over her first, and goes outwards from there; what she burns lights them from near
        float d = sqrt(((float)c.index + 0.5f) / c.user1.y), there = length(c.cameraPosition - s.position); float3 her = c.origin + float3(0.0f, c.numbers0.z, 0.0f) - s.position; float near = c.numbers0.w * exp(-dot(her, her) / 2800.0f);
        l.color *= float3(0.110f, 0.022f, 0.016f) * (0.5f + 0.9f * r.z) + heat(c.user1.z) * (q * (0.30f + 0.70f * exp(-2.6f * d)) * (0.45f + 0.9f * r.w) * (c.user1.w > 0.0f ? 0.42f : 0.95f) + 1.5f * near);
        l.alpha *= soft(0.75f * d, 0.75f * d + 0.25f, c.numbers0.y) * (1.0f - soft(0.80f, 1.0f, d)) * soft(1.0f, 6.0f, there); l.scale = c.user1.w > 0.0f ? max(0.26f * there, 24.0f) * (0.95f + 0.4f * r.z) : max(min(0.17f * there, c.user1.x), 21.0f) * (0.75f + 0.5f * r.z); if (c.user1.w > 0.0f) { l.scale.x *= 1.7f; l.roll = 0.35f * (r.x - 0.5f); l.color *= 0.55f + 1.5f * r.w * r.w; } if (c.user1.w > 0.0f) l.alpha *= soft(176.0f, 214.0f, c.cameraPosition.y - c.origin.y);          // what one sees from below is never large, and as large as it is when they fly through it; the sea always is: the sky, which lies under it too, would hide it else
    }
    else if (kind == 9u) { l.color *= heat(c.user1.x + 0.35f * t); l.alpha *= soft(0.0f, 0.25f, t) * (1.0f - soft(0.93f, 1.0f, t)); l.scale *= 0.6f + 0.8f * r.y; l.scale.y = l.scale.x + 0.035f * min(length(s.velocity), 22.0f); }
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
