// Her rage, what becomes of the ground round her as she charges herself up (blocks/dragon.vfx.json, "dragon-rage-ground", "dragon-rage-blast"): low flames creep outwards from her claws and leave it black, the ground breaks open from
// under her hands and glows, stones lift and hang, the roar drives dust and fire before it. What lies on her: rage.hlsl.
//
// The effect stands on the ground between her feet, z the way her nose points.
//   number0      the second of her charge (0 she lies hurt, 2.5 it begins, 6.66 she roars, 9 to 13.4 she winds herself up, 14 she springs). Plus 32 for players who want steady light.
//   number1..7   how much higher the ground lies at seven spots 8 m round it
//
//   user0.x  what it is               user0.y                 user0.z                 user0.w                 user1.x                user1.y              user1.z               user1.w
//    6 flames that creep outwards      above 0: only burn, so wide                  how wide, metres        of how many             -                      -                    -                     -
//    7 the ground breaks open          hand, metres aside      ahead                   fingers of it           one piece, metres      how hot; 0: black    from this second on   how far it runs
//    8 stones that lift                from, metres            to                      how high                from this second on    -                    -                     -
//   10 thrown out along the ground     how fast                slows down              from, metres            lifts                  how hot; 0: dust     -                     -
//   15 drawn to her over the ground    from, metres            -                       how high                how hot; 0: dust     how far it turns     -                     -
//   16 furrows of her claws            one piece, metres       of how many a claw      -                       how hot; 0: black    -                    -                     -
//   17 earth her claws throw back      how fast                falls                   -                       -                    -                    -                     -
//   18 her heart's light on the ground ahead of the middle     how wide                -                       how hot              -                    -                     -
//   12 bursts up at the launch       how fast up             falls                   opens by, radians       from, metres           how hot; 0: earth    slows down            -
//   11 smoke off the burnt ground      how fast up             leans with the wind     -                       -                      -                    -                     -
#include "rage.hlsli"

static const float Fps = 24.0f, Each = 42.0f, Scorched = 6.0f;       // the fire's sheet: pictures a second, pictures of one fire; how far the ring goes: whoever is within it is scorched

// ---- the ground
float second_of(KilnContext c) { return c.numbers0.x >= 32.0f ? c.numbers0.x - 32.0f : c.numbers0.x; }
float spot(KilnContext c, uint i) { return i < 3u ? (i == 0u ? c.numbers0.y : i == 1u ? c.numbers0.z : c.numbers0.w) : (i == 3u ? c.numbers1.x : i == 4u ? c.numbers1.y : i == 5u ? c.numbers1.z : c.numbers1.w); }
float rises(KilnContext c, float2 to)                          // how much higher it lies there, metres from the middle in the world
{
    if (dot(to, to) < 1e-8f) return 0.0f;
    float3 z = ahead(c); float x = frac((atan2(to.x, to.y) - atan2(z.x, z.z)) / Tau + 2.0f) * 7.0f; uint i = (uint)x % 7u;
    return lerp(spot(c, i), spot(c, (i + 1u) % 7u), frac(x)) * min(length(to) / 8.0f, 1.3f);
}
float2 turned(KilnContext c, float2 p) { float3 z = ahead(c); return float2(z.z * p.x + z.x * p.y, -z.x * p.x + z.z * p.y); }
float drawn(float at) { return 1.0f - deep(at); }               // as she winds herself up all fire round her is drawn into her
static const float2 Hand = float2(3.5f, 3.0f);
// The second in which the fire comes to a place: from her claws outwards, first in tongues, for the ground does not burn alike everywhere.
float2 spot_of(KilnContext c, float4 r, uint i) { return round_((float)i * 2.399963f + 0.9f * r.x) * (c.user0.y > 0.0f ? c.user0.y : Scorched * 1.02f) * sqrt(((float)i + 0.2f + 0.6f * r.y) / max(c.user0.w, 1.0f)); }
float comes(float2 p) { float near = min(min(length(p - Hand), length(p - float2(-Hand.x, Hand.y))), length(p) + 1.4f); return Begins + 0.15f + 0.50f * near + 1.5f * kiln_noise(float3(p * 0.62f, 3.0f)); }
float burns(float2 p, float4 r, float at)                    // 0 to 1: it catches, stands and is out again. Only at the edge of what she scorches it stays, in tongues with gaps between them
{
    float t = at - comes(p), stays = soft(4.9f, 5.5f, length(p)) * step(0.42f, r.w), lasts = 0.7f + 1.5f * r.z * r.z;
    return soft(0.0f, 0.45f, t) * max(1.0f - soft(lasts, lasts + 0.7f, t), stays * (0.40f + 0.35f * r.x)) * (t > 0.0f ? 1.0f : 0.0f);
}

// What is drawn to her: from far out over the ground, slowly at first and then faster and faster, in under her breast.
float3 inwards(KilnContext c, float4 r, float t)
{
    float k = t * sqrt(t), far = lerp(c.user0.y * (0.45f + 0.55f * sqrt(r.y)), 0.6f, k); float2 p = turned(c, round_(Tau * r.x + c.user1.y * (r.w - 0.5f) * k) * far + float2(0.0f, 0.9f) * k);
    return c.origin + float3(p.x, rises(c, p) + 0.12f + c.user0.w * r.z * (0.35f + 0.65f * sin(3.14f * t)) + 1.0f * soft(0.72f, 1.0f, t), p.y);
}
// Her claws plough back towards her as she winds herself up: where each hand strikes, and where it comes to rest under her elbow. Her left one first; x is to her right.
float2 claws(float side, float u) { return side < 0.5f ? lerp(float2(-3.41f, 3.15f), float2(-2.70f, 2.03f), u) : lerp(float2(3.30f, 2.78f), float2(2.63f, 1.73f), u); }
float ploughed(float at) { return soft(Falls + 0.12f, Falls + 1.12f, at); }

void begin(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c); s.aux = asfloat(0x3f800000u | (uint)(kiln_random(s) * 8388607.0f)); float4 r = own(s); float q = second_of(c);
    float3 up = float3(0.0f, 1.0f, 0.0f);
    if (kind == 6u) { s.roll = 0.0f; s.spin = 1.0f; }
    else if (kind == 10u) { s.velocity = 0.0f; }
    else if (kind == 12u) {
        float2 d = round_(Tau * r.x), p = d * c.user1.x * sqrt(r.y); float a = c.user0.w * r.z, v = c.user0.y * (0.35f + 0.65f * r.w);
        s.position = c.origin + float3(p.x, rises(c, p) + 0.2f, p.y); s.velocity = float3(d.x * sin(a), cos(a), d.y * sin(a)) * v;
    }
    else if (kind == 15u) { if (kiln_random(s) > pulls(q)) { s.alive = false; return; } s.position = inwards(c, r, 0.0f); }
    else if (kind == 17u) {
        if (q < Falls + 0.1f || q > Falls + 1.1f) { s.alive = false; return; }
        float2 p = turned(c, claws(floor(r.x * 2.0f), ploughed(q)) + (r.yz - 0.5f) * float2(0.9f, 0.5f)), d = turned(c, float2(r.w - 0.5f, -1.0f));
        s.position = c.origin + float3(p.x, rises(c, p) + 0.1f, p.y); s.velocity = float3(d.x, 0.5f + 0.9f * r.z, d.y) * c.user0.y * (0.4f + 0.6f * r.y);
    }
    else if (kind == 11u) {
        if (kiln_random(s) > drawn(q)) { s.alive = false; return; }
        float2 p = round_(Tau * r.x) * Scorched * sqrt(r.y); float since = q - comes(p); if (since < -0.5f || since > 1.6f + 2.0f * r.w) { s.alive = false; return; } p = turned(c, p);
        s.position = c.origin + float3(p.x, rises(c, p) + 0.25f, p.y); s.velocity = up * c.user0.y * (0.6f + 0.8f * r.z);
    }
}

void flow(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c); float4 r = own(s); float at = second_of(c); float3 up = float3(0.0f, 1.0f, 0.0f);
    if (kind == 6u) {
        float2 p = spot_of(c, r, c.index); p = turned(c, p); float3 foot = c.origin + float3(p.x, rises(c, p), p.y), v = c.cameraPosition - foot; float flat = max(length(v.xz), 0.01f), back = min(0.72f * max(atan2(v.y, flat) - 0.14f, 0.0f), 1.0f);
        float3 h = float3(v.x, 0.0f, v.z) / flat; s.velocity = (h * cos(back) + up * sin(back)) * 0.001f;
        s.position = foot + (up * cos(back) - h * sin(back)) * 0.36f * c.user0.z * c.scale;
        s.age = (floor(r.y * 3.0f) * Each + min(fmod(r.z * Each + s.roll * Fps * (0.88f + 0.24f * r.w), Each), Each - 0.01f)) / Fps;
    }
    else if (kind == 7u) {
        float m = max(c.user0.w, 1.0f), f = (float)(c.index % (uint)m), k = floor((float)c.index / m); float a = Tau * (f + 0.35f * mixes((uint)f * 71u + (uint)(c.user0.y + 40.0f)).x) / m, far = (k + 0.5f) * c.user1.x * 0.52f;
        a += 0.55f * kiln_noise(float3(far * 0.55f, f * 5.1f, c.user0.y));
        float2 p = turned(c, c.user0.yz + round_(a) * far); s.position = c.origin + float3(p.x, rises(c, p) + 0.06f + 0.01f * r.x + (c.user1.y > 0.0f ? 0.03f : 0.0f), p.y); s.velocity = 0.0f; s.age = (floor(r.y * 4.0f) + 0.5f) / Fps;
    }
    else if (kind == 8u) {
        float a = Tau * r.x, far = lerp(c.user0.y, c.user0.z, sqrt(r.y)), from = c.user1.x + 1.7f * r.z + 0.08f * far, u = soft(from, from + 1.4f, at), in_ = soft(0.15f + 0.55f * r.y, 0.45f + 0.55f * r.y, deep(at)); float2 p = lerp(round_(a) * far, turned(c, float2(0.0f, 0.9f)), in_);
        float shakes = soft(Reddens, Roars, at) * 0.02f + soft(Holds - 0.3f, Holds, at) * 0.03f;
        s.position = c.origin + float3(p.x, rises(c, p) + 0.04f + lerp(u * c.user0.w * (0.2f + r.w * r.w) * (0.9f + 0.1f * sin(s.age * 1.7f + 9.0f * r.x)), 1.1f, in_), p.y) + kiln_noise(float3(s.age * 23.0f, r.x * 50.0f, r.y * 9.0f)) * shakes * u;
        s.velocity = 0.0f;
    }
    else if (kind == 10u) {
        float a = (c.index + 0.8f * r.x) * 2.399963f, v = c.user0.y * (0.55f + 0.45f * r.y), far = c.user0.w + v * (1.0f - exp(-c.user0.z * s.age)) / c.user0.z; float2 d = round_(a), p = d * far;
        s.position = c.origin + float3(p.x, rises(c, p) + 0.35f + c.user1.x * r.z * s.age / (1.0f + 0.5f * s.age), p.y);
        s.velocity = float3(d.x, 0.12f * r.z, d.y) * v * exp(-c.user0.z * s.age);
    }
    else if (kind == 12u) { s.velocity *= exp(-c.user1.z * c.dt); s.velocity.y -= c.user0.z * c.dt; if (s.position.y < c.origin.y + 0.05f && s.velocity.y < 0.0f) { s.position.y = c.origin.y + 0.05f; s.velocity = 0.0f; } }
    else if (kind == 15u) { float3 p = inwards(c, r, c.t); s.velocity = (inwards(c, r, min(c.t + 0.02f, 1.0f)) - inwards(c, r, max(c.t - 0.02f, 0.0f))) * 22.0f; s.position = p; }
    else if (kind == 16u) {
        float n = max(c.user0.z, 1.0f), claw = floor((float)c.index / n), side = floor(claw / 4.0f), finger = claw - 4.0f * side - 1.5f, u = ((float)c.index - n * claw + 0.5f) / n;
        float2 a = claws(side, 0.0f), b = claws(side, 1.0f), d = normalize(b - a), p = turned(c, lerp(a, b, u) + float2(-d.y, d.x) * finger * 0.30f + (r.xy - 0.5f) * 0.06f);
        s.position = c.origin + float3(p.x, rises(c, p) + 0.09f + (c.user1.x > 0.0f ? 0.02f : 0.0f), p.y); s.velocity = 0.0f;
    }
    else if (kind == 17u) { s.velocity.y -= c.user0.z * c.dt; if (s.position.y < c.origin.y - 0.2f) s.alive = false; }
    else if (kind == 18u) { float2 p = turned(c, float2(0.0f, c.user0.y)); s.position = c.origin + float3(p.x, rises(c, p) + 0.12f, p.y); s.velocity = 0.0f; }
    else if (kind == 11u) { float3 w = c.wind; w.y = 0.0f; w /= max(length(w), 1.0f); s.velocity += (kiln_curl(s.position * 0.5f + r.x, s.age) * 0.7f + w * c.user0.z) * c.dt; s.velocity.xz *= exp(-0.8f * c.dt); }
}

void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint kind = what(c); float4 r = own(s); float t = c.t, q = second_of(c), blinks = kiln_noise(float3(s.age * 8.0f, r.y * 50.0f, 0.0f));
    if (kind != 7u && kind != 16u && kind != 18u) l.alpha *= soft(0.6f, 1.6f, length(c.cameraPosition - s.position));          // nothing flies into the camera
    if (kind == 6u) {
        float2 p = spot_of(c, r, c.index); float tall = 0.35f + 1.25f * r.x * r.x * soft(-0.4f, 0.5f, kiln_noise(float3(p * 0.8f, 9.0f)) + 0.3f * r.y), stands = (c.user0.y > 0.0f ? 0.55f + 0.45f * r.x : burns(p, r, q)) * drawn(q), w = c.user0.z * c.scale * (0.7f + 0.5f * tall);
        stands *= 0.85f + 0.15f * sin(s.roll * (3.0f + 2.0f * r.w) + 9.0f * r.x);
        l.scale = float3(w * (0.6f + 0.4f * stands), w * 1.45f * tall * (0.12f + 0.95f * stands), 1.0f); l.alpha *= soft(0.04f, 0.3f, stands); l.roll = 0.0f;
    }
    else if (kind == 7u) {
        float m = max(c.user0.w, 1.0f), far = (floor((float)c.index / m) + 0.5f) * c.user1.x * 0.52f, run = c.user1.w * (0.68f * soft(c.user1.z, c.user1.z + 2.6f, q) + 0.32f * deep(q)), on = soft(far - 0.6f, far + 0.5f, run);
        l.roll = Tau * r.x; l.scale = c.user1.x * c.scale * (0.8f + 0.4f * r.z) * (1.0f - 0.45f * far / max(c.user1.w, 1.0f)); l.alpha *= on * (1.0f - 0.35f * far / max(c.user1.w, 1.0f));
        if (c.user1.y > 0.0f) { float fresh = 1.0f - soft(0.0f, 2.2f, run - far), shut = lerp(0.35f, 1.0f, drawn(q)); float u0 = q - (q < Second ? Falls : q < Third ? Second : Third), w = (far - 8.0f * (1.0f - u0 / 1.1f)) / 1.1f, runs = q > Falls && u0 < 1.3f ? exp(-w * w) : 0.0f;          // with each pull a light runs back to her through the cracks
            l.color *= heat(c.user1.y * shut + 0.25f * fresh + 0.35f * runs) * (shut * (0.75f + 0.25f * sin(q * 2.1f + 6.0f * r.w)) + 0.8f * fresh + 1.3f * runs) * (1.0f - soft(Holds - 0.6f, Holds, q) * (q < Springs ? 0.8f : 0.0f)); }
    }
    else if (kind == 8u) { float from = c.user1.x + 1.7f * r.z + 0.08f * lerp(c.user0.y, c.user0.z, sqrt(r.y)); l.scale *= soft(from - 0.1f, from + 0.2f, q) * (0.35f + 1.1f * r.y * r.w + 0.3f * r.z) * (1.0f - soft(0.36f + 0.55f * r.y, 0.45f + 0.55f * r.y, deep(q))); }
    else if (kind == 15u) { l.alpha *= soft(0.0f, 0.2f, t) * (c.user1.x > 0.0f ? 1.0f - soft(0.88f, 1.0f, t) : 1.0f - soft(0.50f, 0.80f, t)); if (c.user1.x > 0.0f) l.color *= heat(c.user1.x + 0.25f * t) * (0.8f + 0.2f * blinks); }
    else if (kind == 16u) {
        float n = max(c.user0.z, 1.0f), claw = floor((float)c.index / n), side = floor(claw / 4.0f), u = ((float)c.index - n * claw + 0.5f) / n; float2 d = turned(c, claws(side, 1.0f) - claws(side, 0.0f));
        l.roll = atan2(d.x, d.y); l.scale = float3(0.55f, 1.7f, 1.0f) * c.user0.y; l.alpha *= soft(u - 0.05f, u + 0.08f, ploughed(q));
        if (c.user1.x > 0.0f) l.color *= heat(c.user1.x) * (1.0f - soft(Falls + 0.5f + 0.9f * u, Falls + 2.4f, q));
    }
    else if (kind == 18u) { float b = q < Springs ? (c.numbers0.x >= 32.0f ? 0.35f : beats(q)) : 0.0f; l.roll = 0.0f; l.scale = c.user0.z * (0.85f + 0.15f * b); float holds = soft(Third, Holds, q) * (q < Springs ? 1.0f : 0.0f); l.color *= heat(c.user1.x + 0.2f * b + 0.25f * holds) * (0.25f + b + 1.2f * holds); l.alpha *= soft(Begins, 5.5f, q); }
    else if ((kind == 10u || kind == 12u) && c.user1.y > 0.0f) { l.color *= heat(c.user1.y + 0.1f * r.z - 0.7f * t) * (0.8f + 0.2f * blinks); }
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
