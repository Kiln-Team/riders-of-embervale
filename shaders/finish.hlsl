// "Finish it": her last fire (blocks/dragon.vfx.json, "dragon-finish-jaws" to "dragon-finish-smoke"). The rage in her skin is her own second look (DragonGlow);
// here is what comes out of her: the fire between her teeth, what bursts out at the blow, the spark that runs back from her chest to her throat, the last smoke.
//
// Those at her head stand at the joint of her head and turn with it: x to her right, y up out of her skull, z ahead to her nose. Metres are those of the wild one (her size 0.75).
//   number0      how much of it, 0 to 1 while she lies there, up to 1.6 as it gathers
//   number7      how far the ground lies below the effect, metres. 0: nobody has said
// She lies on her side, so her jaws open to the side: up in the world is asked for by itself, never by her head.
//
//   user0.x  what it is               user0.y                 user0.z                 user0.w               user1.x                user1.y              user1.z               user1.w
//    1 the coals in her throat        up, in her head         ahead, in her head      how large at 1        towards the camera     how hot              -                     -
//    2 a flame between her teeth      how high it licks       out of her mouth        as wide as the block  from this much on      hotter by            -                     -
//    3 a spark that rises there       how fast up             curl                    from this much on     -                      -                    -                     -
//    4 a ray of light at the blow     how long                how wide at the teeth   opens by, radians     how hot                fades by the length  -                     -
//    5 thrown out at the blow         slowest                 fastest                 opens by, radians     falls                  lies on, seconds     how hot               slows down
//    6 leaves the running spark       strewn, metres          up                      curl                  how hot                -                    -                     -
//    7 the breath over the ground     how fast                slows down              opens by, radians     how high               lifts                -                     -
//    8 smoke out of her jaws          how fast up             slows down              sways, metres         widens                 leans with the wind  from so much of them  -
//    9 stays where the block put it   up                      curl                    lies on, seconds      falls                  how hot              -                     -
//   10 dust under a falling wing     how fast                slows down              the wing's half, m    lifts                  runs along it, m/s   from here on it, m     -
//   11 thrown up by a falling wing   how high                how far aside           the wing's half, m    falls                  runs along it, m/s   from here on it, m     how hot; 0: a stone
#include "kiln_hooks.hlsl"

static const float Tau = 6.2831853f;
// Her mouth in the frame of her head: the corners of her lips, and where the teeth of the upper and of the lower jaw end.
static const float3 Corner = float3(0.23f, -0.17f, 0.42f), Upper = float3(0.13f, -0.26f, 1.62f), Lower = float3(0.13f, -0.86f, 1.42f);

float4 own(KilnSprite s)                // four numbers that stay the particle's own
{
    uint4 h = (uint)s.aux + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}
float born(KilnSprite s) { return frac(s.aux) * 2.0f; }                 // how much of it there was when it was born
uint what(KilnContext c) { return (uint)(c.user0.x + 0.5f); }
float much(KilnContext c) { return clamp(c.numbers0.x, 0.0f, 1.99f); }
float soft(float a, float b, float x) { x = saturate((x - a) / (b - a)); return x * x * (3.0f - 2.0f * x); }
float3 world(KilnContext c, float3 p) { return c.origin + kiln_rotate(c.rotation, p) * c.scale; }

// Dark red, red, orange, yellow, nearly white: as in dive.hlsl.
float3 heat(float q)
{
    q = saturate(q) * 4.0f;
    float3 a = float3(0.30f, 0.022f, 0.006f), b = float3(0.95f, 0.13f, 0.022f), d = float3(1.35f, 0.42f, 0.07f), e = float3(1.6f, 0.92f, 0.32f), f = float3(1.9f, 1.55f, 1.05f);
    return q < 1.0f ? lerp(a, b, q) : q < 2.0f ? lerp(b, d, q - 1.0f) : q < 3.0f ? lerp(d, e, q - 2.0f) : lerp(e, f, q - 3.0f);
}

// A place in the opening of her mouth: along it from the corners (0) to her nose (1), from the lower teeth (0) to the upper (1), and which side of it.
float3 teeth(float along_, float high, float side)
{
    float3 u = lerp(Corner, Upper, along_), l = lerp(Corner, Lower, along_), p = lerp(l, u, high);
    p.x *= side;
    return p;
}
// Out of the opening, away from the bones of it: down out of her skull and ahead.
float3 out_(KilnContext c) { return kiln_rotate(c.rotation, float3(0.0f, -0.80f, 0.60f)); }
// The same like a fan as wide as her mouth is long, and a little to both sides.
float3 fan(KilnContext c, float4 r)
{
    float a = 0.65f + (r.x - 0.5f) * 2.0f * c.user0.w, b = (r.z - 0.5f) * 0.9f * c.user0.w;
    return kiln_rotate(c.rotation, normalize(float3(sin(b), -cos(a), sin(a))));
}
float ray(KilnContext c, float4 r, float t) { return c.user0.y * (0.5f + 0.7f * r.y) * soft(-0.1f, 0.3f, t) * c.scale; }

// A wing strikes with its hand, and from there the blow runs along the ground to both ends of it: where on the wing this piece is, metres from the effect along it, and how long it waits.
float struck(KilnContext c, float4 r) { float a = 2.0f * r.x - 1.0f; return clamp(c.user1.z + a * abs(a) * 1.6f * c.user0.w, -c.user0.w * 1.15f, c.user0.w * 1.15f); }
float waits(KilnContext c, float4 r) { return what(c) >= 10u && c.user1.y > 0.0f ? abs(struck(c, r) - c.user1.z) / c.user1.y + 0.03f * r.y : 0.0f; }

void begin(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c); float q = much(c);
    s.aux = floor(kiln_random(s) * 8191.0f) + min(q * 0.5f, 0.99f);
    float4 r = own(s); float side = r.w < 0.5f ? -1.0f : 1.0f;
    float3 up = float3(0.0f, 1.0f, 0.0f);
    if (kind == 2u) {
        if (kiln_random(s) > soft(c.user1.x, c.user1.x + 0.8f, q)) { s.alive = false; return; }
        s.position = world(c, teeth(0.12f + 0.78f * r.x, r.y < 0.5f ? 0.12f : 0.9f, side)); s.velocity = up;
    }
    else if (kind == 3u) {
        if (kiln_random(s) > saturate(q - c.user0.w)) { s.alive = false; return; }
        s.position = world(c, teeth(0.1f + 0.85f * r.x, r.y, (2.0f * r.z - 1.0f)));
        s.velocity = (up * c.user0.y * (0.4f + 0.9f * r.w) * (0.6f + 0.6f * q) + out_(c) * (0.25f + 0.5f * r.z)) * c.scale;
    }
    else if (kind == 4u) { s.position = world(c, teeth(0.15f + 0.75f * r.x, 0.5f, 0.0f)); s.velocity = fan(c, r); }
    else if (kind == 5u) {
        // out of the opening like a fan as wide as her mouth is long, and a little to both sides
        float3 to = fan(c, r);
        s.position = world(c, teeth(0.15f + 0.8f * r.y, r.w, 2.0f * r.z - 1.0f));
        s.velocity = (to + up * 0.25f) * lerp(c.user0.y, c.user0.z, r.w * r.w) * c.scale;
    }
    else if (kind == 6u) {
        if (kiln_random(s) > q) { s.alive = false; return; }
        s.position = c.origin + kiln_random_direction(s) * c.user0.y * sqrt(r.x) * c.scale;
        s.velocity = up * c.user0.z * (0.3f + r.y) * c.scale;
    }
    else if (kind == 7u) {
        float3 way = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f)); way.y = 0.0f; way /= max(length(way), 0.01f);
        float a = (r.x + r.y - 1.0f) * c.user0.w; float3 aside = float3(way.z, 0.0f, -way.x), to = way * cos(a) + aside * sin(a);
        s.position = world(c, teeth(0.8f + 0.4f * r.z, 0.3f * r.w, 2.0f * r.y - 1.0f)); float low = c.origin.y - c.numbers1.w + c.user1.x * (0.4f + 0.6f * r.z); s.position.y = min(s.position.y, low);
        s.velocity = (to * c.user0.y * (0.35f + 0.65f * r.z) + up * c.user1.y * r.w * r.w) * c.scale;
    }
    else if (kind == 10u) {             // pressed out to both sides of it and off its end, along the ground: what has fallen stays in sight
        float3 along = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f)), aside = float3(along.z, 0.0f, -along.x) * side;
        s.position = c.origin + (along * struck(c, r) + aside * (0.5f + 0.5f * r.y) + up * 0.1f) * c.scale; s.velocity = 0.0f;
    }
    else if (kind == 11u) {
        float3 along = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f)), aside = float3(along.z, 0.0f, -along.x) * side;
        s.position = c.origin + (along * struck(c, r) + aside * (0.15f + 0.75f * r.y) + up * 0.05f) * c.scale; s.velocity = 0.0f;
    }
    else if (kind == 8u) {
        if (kiln_random(s) > q) { s.alive = false; return; }
        float wide = c.user1.z > 0.0f ? c.user1.z : 0.5f;
        s.position = world(c, teeth(0.6f + wide * (r.x - 0.5f), 0.75f, 0.3f * (2.0f * r.z - 1.0f)));
        s.velocity = up * c.user0.y * (0.85f + 0.3f * r.y) * c.scale;
    }
}

void lands(inout KilnSprite s, KilnContext c, float lies)
{
    if (c.numbers1.w <= 0.0f || lies <= 0.0f) return;
    float low = c.origin.y - c.numbers1.w + 0.03f;
    if (s.position.y < low) { s.position.y = low; s.velocity *= exp(-14.0f * c.dt); s.velocity.y = 0.0f; }
}

void flow(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c); float4 r = own(s); float side = r.w < 0.5f ? -1.0f : 1.0f;
    float3 up = float3(0.0f, 1.0f, 0.0f); float curl = 0.0f, fine = 0.8f;          // curl is asked for once, at the end: it is the dearest thing here
    if (kind == 1u) {
        float3 p = world(c, float3(0.0f, c.user0.yz)), to = c.cameraPosition - p;
        s.position = p + to / max(length(to), 0.01f) * c.user1.x * c.scale; s.velocity = 0.0f;
    }
    else if (kind == 2u) {              // it holds on to the tooth it came from, licks out and up, and is drawn into a point
        float t = c.t, rises = t * (0.55f + 0.45f * t), h = c.user0.y * (0.5f + 0.7f * r.z) * (0.5f + 0.5f * born(s));
        float3 foot = world(c, teeth(0.12f + 0.78f * r.x, r.y < 0.5f ? 0.12f : 0.9f, side));
        float3 bent = float3(kiln_noise(float3(r.x * 40.0f, s.age * 5.0f, 1.0f)), 0.0f, kiln_noise(float3(r.x * 40.0f, s.age * 5.0f, 9.0f))) * 0.10f * t;
        s.position = foot + (out_(c) * c.user0.z * sqrt(t) + up * h * rises + bent) * c.scale;
        s.velocity = normalize(out_(c) * c.user0.z * (1.0f - t) + up * h + bent * 3.0f);
    }
    else if (kind == 4u) { float3 to = fan(c, r); s.position = world(c, teeth(0.15f + 0.75f * r.x, 0.5f, 0.0f)) + to * 0.5f * ray(c, r, c.t); s.velocity = to; }          // its sheet stands on its lower edge
    else if (kind == 3u || kind == 6u) {
        curl = kind == 3u ? c.user0.z : c.user0.w; fine = 1.1f;
        s.velocity *= exp(-0.7f * c.dt);
    }
    else if (kind == 5u) {
        s.velocity *= exp(-c.user1.w * c.dt); s.velocity.y -= c.user1.x * c.dt * c.scale;
        curl = 3.0f * saturate(s.age * 2.0f); lands(s, c, c.user1.y);
    }
    else if (kind == 7u) {
        s.velocity *= exp(-c.user0.z * c.dt);
        curl = 1.2f;
        float low = c.origin.y - c.numbers1.w + 0.04f; if (c.numbers1.w > 0.0f && s.position.y < low) { s.position.y = low; s.velocity.y = abs(s.velocity.y) * 0.4f; }
    }
    else if (kind >= 10u) {
        float at = waits(c, r);
        if (s.age < at) { s.velocity = 0.0f; return; }
        if (s.age - c.dt < at) {            // now the blow is here: away from where the wing struck, and to its own side
            float3 along = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f)), aside = float3(along.z, 0.0f, -along.x) * side; float on = struck(c, r) - c.user1.z;
            if (kind == 10u) s.velocity = ((aside * (0.45f + 0.55f * r.z) + along * clamp(on * 0.25f, -0.35f, 0.7f)) * c.user0.y + up * c.user1.x * r.y) * c.scale;
            else s.velocity = (aside * c.user0.z * (0.2f + 0.8f * r.z) + along * clamp(on * 0.5f, -1.4f, 1.4f) + up * c.user0.y * (0.3f + 0.7f * frac(r.y * 7.3f)) * (1.0f - 0.35f * saturate(abs(on) / c.user0.w))) * c.scale;
        }
        else if (kind == 10u) s.velocity *= exp(-c.user0.z * c.dt);
        else { s.velocity.y -= c.user1.x * c.dt * c.scale; s.velocity *= exp(-0.35f * c.dt); if (s.position.y < c.origin.y + 0.02f && s.velocity.y < 0.0f) s.velocity = 0.0f; }
        if (kind == 10u || c.user1.w > 0.0f) curl = kind == 10u ? 0.6f : 3.0f;
    }
    else if (kind == 8u) {
        // Every piece comes by the same bends as those before it, so that it stays one thread of smoke and no cloud. It rises slower and slower and leans over.
        float h = c.user0.y * (1.0f - exp(-c.user0.z * s.age)) / max(c.user0.z, 0.01f), bends = min(h * 0.45f, 1.0f) * c.user0.w;
        float v = c.user0.y * exp(-c.user0.z * s.age) * (0.85f + 0.3f * r.y);
        float3 way = float3(sin(h * 1.9f + 0.4f) + 0.5f * sin(h * 4.3f + 2.0f), 0.0f, sin(h * 1.6f + 2.6f) + 0.5f * sin(h * 3.7f + 5.0f)) * 0.6f;
        float3 wind = c.wind; wind.y = 0.0f; wind /= max(length(wind), 1.0f);
        s.velocity = (up * v + way * bends * v + wind * c.user1.y * soft(0.4f, 2.5f, h) + (float3(r.x, 0.0f, r.z) - float3(0.5f, 0.0f, 0.5f)) * c.user1.x) * c.scale;
    }
    else if (kind == 9u) {
        s.velocity.y += (c.user0.y - c.user1.x) * c.dt; curl = c.user0.z;
        lands(s, c, c.user0.w);
    }
    if (curl > 0.0f) s.velocity += kiln_curl(s.position * fine + r.x * 2.0f, s.age) * curl * c.dt;
}

void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    if (what(c) != 1u) l.alpha *= soft(0.5f, 1.3f, length(c.cameraPosition - s.position));          // nothing flies into the camera
    uint kind = what(c); float4 r = own(s); float t = c.t, q = much(c), blinks = kiln_noise(float3(s.age * 8.0f, r.y * 50.0f, 0.0f));
    if (kind == 1u) {
        float n = 0.86f + 0.14f * blinks;
        l.alpha *= soft(0.0f, 0.35f, q) * n;
        l.color *= heat(c.user1.y * (0.45f + 0.55f * saturate(q)) + 0.12f * saturate(q - 1.0f)) * (0.55f + 0.65f * q);
        l.scale = c.user0.w * c.scale * (0.62f + 0.38f * q) * n;
    }
    else if (kind == 2u) {
        l.color *= heat(0.30f + 0.26f * born(s) + c.user1.y - 0.34f * t + 0.08f * r.y);
        l.scale *= (0.65f + 0.7f * r.z) * (0.6f + 0.45f * born(s));
        l.scale.y = l.scale.x * (1.5f + 1.1f * r.x);
        l.alpha *= soft(0.0f, 0.12f, t) * (1.0f - t * t);
    }
    else if (kind == 3u || kind == 6u) {
        l.color *= heat((kind == 6u ? c.user1.x : 0.55f) + 0.15f * r.z - 0.45f * t) * (0.6f + 0.4f * blinks);
        l.scale *= 0.55f + 0.9f * r.w * r.w;
        l.scale.y = max(l.scale.x, l.scale.x * 0.6f + 0.030f * length(s.velocity));
    }
    else if (kind == 4u) {
        l.alpha *= soft(0.0f, 0.18f, t) * (1.0f - soft(0.25f, 1.0f, t)) * (0.45f + 0.55f * r.y);
        l.color *= heat(c.user1.x - 0.35f * t);
        l.scale = float3(c.user0.z * (0.5f + r.z), ray(c, r, t) / max(c.scale, 0.01f), 1.0f) * c.scale;
    }
    else if (kind == 5u) {
        float cools = saturate(s.age / max(s.life, 0.01f)), lies = c.numbers1.w > 0.0f && s.position.y < c.origin.y - c.numbers1.w + 0.05f ? 1.0f : 0.0f;
        l.color *= heat(c.user1.z + 0.15f * r.z - 0.75f * cools) * (0.7f + 0.3f * blinks);
        l.scale *= 0.5f + r.z * r.z;
        l.scale.y = lerp(max(l.scale.x, l.scale.x * 0.6f + 0.028f * length(s.velocity)), l.scale.x, lies);
    }
    else if (kind == 8u) { l.scale *= 0.75f + 0.5f * r.x; l.alpha *= 0.7f + 0.3f * r.y; }
    else if (kind >= 10u) {
        float since = s.age - waits(c, r); l.alpha *= since <= 0.0f ? 0.0f : kind == 10u ? soft(0.0f, 0.12f, since) : 1.0f;
        if (kind == 11u) l.scale *= 0.55f + 0.9f * r.w * r.w;
        if (kind == 11u && c.user1.w > 0.0f) { l.color *= heat(c.user1.w + 0.15f * r.z - 0.6f * t) * (0.7f + 0.3f * blinks); l.scale.y = max(l.scale.x, l.scale.x * 0.6f + 0.028f * length(s.velocity)); }
    }
    else if (kind == 9u) {
        l.color *= heat(c.user1.y + 0.15f * r.z - 0.6f * t) * (0.7f + 0.3f * blinks);
        l.scale *= 0.5f + 0.9f * r.w * r.w; l.scale.y = max(l.scale.x, l.scale.x * 0.6f + 0.028f * length(s.velocity));
    }
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
