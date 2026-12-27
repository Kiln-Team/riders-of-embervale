// The meteor: the dragon falls burning out of the sky, and burning rocks fly up out of her crater and come down (blocks/dragon.vfx.json, "dragon-comet" to "dragon-breaks-out").
//
// What the code tells a running effect:
//   number0        seconds: of a rock and of its sign until it strikes. Below 0: called off. Of her own flames: how hard they burn, 0 to 1. 0: what the block says
//   number1..3     of a rock: how fast it leaves its start, metres a second in the world's axes (RockFlight.cs). The effect stands at the start; the solid rock in the same block flies by itself, by the same numbers
//
//   user0.x  what it is (below) + 256 if it carries the look: such a one is drawn at every distance, a small thing only near by
//
//   what it is                      user0.y               user0.z               user0.w              user1.x            user1.y             user1.z              user1.w
//    1 left behind on its way       how many              lives, seconds        strewn, metres       rises, m/s         gravity of the rock takes along, share   comes out from this second on
//    2 flames that cling to it      how many              one round, seconds    round it, metres     trails, seconds    gravity of the rock -                    -
//    3 its glow                     -                     -                     -                    -                  gravity of the rock -                    -
//    4 on the ground of the sign    0 burnt 1 dark crack 2 glowing crack 3 glow 4 glow over it, m high              how many           seconds             -                    -
//    5 a flame of the sign          radius                how many              earliest, share      -                  seconds             -                    -
//    6 sparks that rise from it     radius                how high              one round, seconds   -                  seconds             0 spark 1 smoke 2 pebble
//    7 flames off her body          strewn, metres        falls, m/s            takes along, share   -                  -                   -                    -
//    8 the glow round her           metres to the camera  -                     -                    -                  -                   -                    -
//    9 out of the crater's rim      radius                lowest, m/s           fastest, m/s         outwards, share    degrees round ahead gravity              drag
#include "kiln_hooks.hlsl"

static const float Tau = 6.2831853f;
static const float Near = 70.0f, Far = 150.0f;      // from here on half of the small things are gone, and from here on all of them, and every other of the rest

float4 mixes(uint seed)                 // four numbers out of one, 0 to 1
{
    uint4 h = seed + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}
float4 own(KilnSprite s) { return mixes(asuint(s.aux)); }
uint what(KilnContext c) { return (uint)(c.user0.x + 0.5f) % 32u; }
bool carries(KilnContext c) { return c.user0.x > 255.5f; }
float seconds(KilnContext c, float otherwise) { return c.numbers0.x > 0.01f ? c.numbers0.x : otherwise; }

// ---- a rock. Its solid body is moved by Kiln step by step; where the steps are long it falls a little lower than the formula, so the step is in here too.
float3 fast(KilnContext c) { return dot(c.numbers0.yzw, c.numbers0.yzw) > 1.0f ? c.numbers0.yzw : float3(8.0f, -22.0f, 0.0f); }
float3 rock(KilnContext c, float t) { return c.origin + fast(c) * t - float3(0.0f, 0.5f * c.user1.y * t * (t + c.dt), 0.0f); }
float3 speed(KilnContext c, float t) { return fast(c) - float3(0.0f, c.user1.y * t, 0.0f); }

float born(KilnContext c, float4 r, float all) { return max(c.user1.w, all * ((float)c.index + 0.35f + 0.3f * r.x) / max(c.user0.y, 1.0f)); }
float3 left(KilnContext c, float4 r, float from, float t)
{
    float3 v = speed(c, from); float e = (1.0f - exp(-3.0f * t)) / 3.0f;
    return rock(c, from) + (r.yzw - 0.5f) * 2.0f * c.user0.w * (0.5f + 1.2f * t) * c.scale + v * c.user1.z * e + float3(0.0f, c.user1.x * t, 0.0f);
}

// ---- the ground of a sign: the effect's own up is the slope's
float3 on(KilnContext c, float a, float far, float up) { return c.origin + kiln_rotate(c.rotation, float3(sin(a) * far, up, cos(a) * far)) * c.scale; }
uint pattern(KilnContext c) { return (c.index + asuint(c.origin.x) / 7u + asuint(c.origin.z) / 5u) % 4u; }                      // which picture of vfx/cracks.png
float4 cracked(KilnContext c) { return mixes(asuint(c.origin.x) * 13u + asuint(c.origin.z) * 29u + (c.index % max((uint)c.user1.x, 1u)) * 7919u); }      // the glow lies in the same cracks as the dark

void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s);
    float4 r = own(s);
    uint kind = what(c);
    if (kind == 1u) {
        float all = seconds(c, 1.6f), from = born(c, r, all);
        s.age = -from; s.life = c.user0.z * (0.7f + 0.6f * r.w);
        if (from >= all) s.alive = false;
    }
    else if (kind == 2u || kind == 3u) s.life = seconds(c, 1.6f);
    else if (kind == 4u) {
        uint layer = (uint)(c.user0.y + 0.5f);
        float all = seconds(c, c.user1.y); s.life = all + (layer == 0u ? 3.5f : layer == 1u ? 2.0f : 0.3f);
        if (layer == 1u || layer == 2u) { s.age = 1000.0f * (float)pattern(c); s.life += s.age; s.roll = Tau * cracked(c).w; }              // its picture is the one its age says (0.001 a second)
        if (layer == 0u) s.roll = Tau * r.w;
    }
    else if (kind == 5u || kind == 6u) s.life = seconds(c, c.user1.y);
    else if (kind == 7u) {
        // Born somewhere along the way she has come in this step, so that the streak has no gaps however fast she falls.
        s.position += float3(0.0f, c.user0.z * c.dt * r.x, 0.0f);
        s.velocity += float3(0.0f, -c.user0.z * c.user0.w * (0.6f + 0.8f * r.y), 0.0f);
    }
    else if (kind == 9u) {
        float a = radians(c.user1.y) * (2.0f * r.x - 1.0f) , up = lerp(c.user0.z, c.user0.w, r.y * r.y);
        float3 out_ = kiln_rotate(c.rotation, float3(sin(a), 0.0f, cos(a)));
        s.position = c.origin + (out_ * c.user0.y * (0.86f + 0.2f * r.z) - float3(0.0f, 0.5f * r.w, 0.0f)) * c.scale;
        s.velocity = (out_ * up * c.user1.x * (0.4f + 1.2f * r.w) + float3(0.0f, up, 0.0f)) * c.scale;
        s.age = -0.16f * r.z;
    }
}

void flow(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    float4 r = own(s);
    bool off = c.numbers0.x < 0.0f;
    if (off && kind != 7u && kind != 8u) {              // called off: what waits never comes, the rest is gone in a moment
        if (s.age < 0.0f) s.alive = false;
        s.life = min(s.life, s.age + 0.2f); s.velocity *= 0.9f;
        return;
    }
    float t = s.age;
    if (kind == 1u) {
        if (t < 0.0f) { s.velocity = 0.0f; return; }
        float from = born(c, r, seconds(c, 1.6f));
        float3 now = left(c, r, from, t);
        s.velocity = -speed(c, from) * 0.5f; s.position = now;                       // a flame's tip points back up its way
    }
    else if (kind == 2u) {
        float turn = frac(t / c.user0.z + (float)c.index / max(c.user0.y, 1.0f)), behind = turn * c.user1.x;
        float4 h = mixes((uint)(t / c.user0.z + (float)c.index / max(c.user0.y, 1.0f)) * 97u + c.index * 7919u);
        float3 v = speed(c, t), way = normalize(v), side = normalize(cross(way, float3(0.31f, 0.2f, 0.93f))), other = cross(way, side);
        float a = Tau * h.x;
        s.position = rock(c, t) + (way * (-0.75f - 1.1f * turn) + (side * cos(a) + other * sin(a)) * c.user0.w * (1.0f - 0.45f * turn)) * c.scale - v * behind;
        s.velocity = -v;
    }
    else if (kind == 3u) { s.position = rock(c, t); s.velocity = 0.0f; }
    else if (kind == 4u) {
        uint layer = (uint)(c.user0.y + 0.5f);
        float4 h = layer == 1u || layer == 2u ? cracked(c) : r;
        uint many = max((uint)c.user1.x, 1u);
        s.position = on(c, Tau * h.x, many > 1u && layer != 4u ? c.user0.z * h.y : 0.0f, layer == 0u ? 0.05f : layer == 4u ? c.user0.z : layer == 3u ? 0.25f : 0.07f + 0.02f * (float)layer);
        if (layer == 4u) { float3 to = c.cameraPosition - s.position; float far = max(length(to), 0.01f); s.position += to * min(3.0f / far, 0.3f); }      // it shines through the dust of her blow, which would hide it by day
        s.velocity = 0.0f;
    }
    else if (kind == 5u) {
        float a = (float)c.index * 2.399963f + r.x, far = c.user0.y * sqrt(((float)c.index + 0.5f) / max(c.user0.z, 1.0f));
        s.position = on(c, a, far, 0.0f) + float3(0.0f, 0.45f * c.scale, 0.0f); s.velocity = 0.0f;
    }
    else if (kind == 6u) {
        float all = seconds(c, c.user1.y), x = t / c.user0.w + r.z; float turn = frac(x);
        float4 h = mixes((uint)x * 97u + c.index * 7919u + asuint(c.origin.x));
        float hop = c.user1.z > 1.5f ? 4.0f * turn * (1.0f - turn) * (0.3f + 0.7f * h.w) : turn * (0.4f + 0.6f * h.w);
        s.position = on(c, Tau * h.x, c.user0.y * sqrt(h.y) * (1.0f - 0.25f * turn), 0.05f) + float3(0.35f * sin(turn * 5.0f + h.z * 6.0f) * turn, c.user0.z * hop * (0.5f + 0.5f * saturate(t / all)), 0.0f) * c.scale;
        s.velocity = float3(0.0f, c.user0.z / c.user0.w, 0.0f);
    }
    else if (kind == 7u) s.velocity.y += 3.0f * c.dt;
    else if (kind == 8u) { float3 to = c.cameraPosition - c.origin; s.position = c.origin + to / max(length(to), 0.01f) * c.user0.y * c.scale; }
    else if (kind == 9u) {
        if (t < 0.0f) { s.position -= s.velocity * c.dt; return; }
        s.velocity.y -= c.user1.z * c.dt; s.velocity *= exp(-c.user1.w * c.dt);
    }
}

// Dark, red, orange, nearly white.
float3 heat(float q) { return q < 0.5f ? lerp(float3(0.35f, 0.05f, 0.012f), float3(1.0f, 0.3f, 0.06f), q * 2.0f) : lerp(float3(1.0f, 0.3f, 0.06f), float3(1.5f, 0.85f, 0.32f), q * 2.0f - 1.0f); }

void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    float4 r = own(s);
    bool off = c.numbers0.x < 0.0f;
    float t = s.age;
    if (t < 0.0f) { l.visible = false; return; }
    if (kind == 1u) l.scale *= 0.7f + 0.6f * r.y;
    else if (kind == 2u) {
        float turn = frac(t / c.user0.z + (float)c.index / max(c.user0.y, 1.0f)), all = seconds(c, 1.6f);
        l.scale *= (1.0f - 0.45f * turn) * (0.8f + 0.4f * r.y); l.alpha *= sin(3.14159f * saturate(turn * 0.9f + 0.08f)) * saturate(t * 6.0f) * saturate((all - t) * 30.0f + 0.4f);
    }
    else if (kind == 3u) l.alpha *= saturate(t * 5.0f) * (0.9f + 0.1f * sin(t * 31.0f));
    else if (kind == 4u) {
        uint layer = (uint)(c.user0.y + 0.5f);
        float all = seconds(c, c.user1.y), q, over;
        if (layer == 1u || layer == 2u) t -= 1000.0f * (float)pattern(c);
        q = off ? 0.4f : saturate(t / all); over = off ? 0.0f : max(t - all, 0.0f);
        if (layer == 0u) { l.scale *= lerp(0.6f, 1.0f, smoothstep(0.0f, 0.6f, q)) * (0.85f + 0.3f * r.y); l.alpha *= saturate(t * 6.0f) * (1.0f - smoothstep(1.5f, 3.4f, over)); }
        else if (layer == 1u) { l.scale *= lerp(0.55f, 1.0f, smoothstep(0.0f, 0.5f, q)); l.alpha *= saturate(t * 12.0f) * (1.0f - smoothstep(0.6f, 1.9f, over)); }
        else {
            float beat = 0.88f + 0.12f * sin(t * (9.0f + 14.0f * q));
            if (layer == 2u) { l.scale *= lerp(0.55f, 1.0f, smoothstep(0.0f, 0.5f, q)); l.color *= heat(0.3f + 0.33f * q) * beat * lerp(0.8f, 1.25f, q); l.alpha *= saturate(t * 12.0f) * saturate(1.0f - over * 5.0f); }
            else { if (layer == 4u) { float far = distance(c.cameraPosition, s.position); l.scale *= far / (far + min(3.0f, far * 0.43f)); }
                l.scale *= lerp(0.6f, 1.0f, smoothstep(0.0f, 0.6f, q)) * (0.85f + 0.3f * r.y); l.color *= heat(0.26f + 0.32f * q * q) * beat; l.alpha *= lerp(0.55f, 1.0f, q) * saturate(t * 12.0f) * saturate(1.0f - over * 5.0f); }
        }
    }
    else if (kind == 5u) {
        float all = seconds(c, c.user1.y), q = off ? 0.6f : saturate(t / all), mine = c.user0.w + (0.75f - c.user0.w) * r.y, on_ = smoothstep(mine, mine + 0.25f, q);
        float high = on_ * lerp(0.55f, 1.0f, q) * (0.75f + 0.5f * r.w) * (1.0f + 0.1f * sin(t * 13.0f + r.x * 6.0f));
        l.scale *= high; l.alpha *= on_; l.color *= heat(0.55f + 0.4f * q);
    }
    else if (kind == 6u) {
        float all = seconds(c, c.user1.y), turn = frac(t / c.user0.w + r.z), q = off ? 0.6f : saturate(t / all);
        float layer = c.user1.z;
        l.alpha *= layer > 1.5f ? saturate(t * 8.0f) : saturate(turn * 8.0f) * (1.0f - turn * turn) * lerp(0.7f, 1.0f, q) * saturate(t * 12.0f);
        l.scale *= layer < 0.5f ? (0.6f + 0.8f * r.y) * (1.0f - 0.6f * turn) : layer < 1.5f ? lerp(0.4f, 1.5f, turn) : 0.6f + 0.8f * r.y;
    }
    else if (kind == 7u || kind == 8u) {
        float hard = off ? 0.0f : c.numbers0.x > 0.001f ? saturate(c.numbers0.x) : 1.0f;
        l.scale *= (0.45f + 0.55f * hard) * (0.75f + 0.5f * r.y); l.alpha *= kind == 8u ? hard : saturate(hard * 3.0f);
    }
    else if (kind == 9u) l.scale *= 0.65f + 0.7f * r.w;
    if (off) l.alpha *= saturate((s.life - s.age) * 5.0f);

    // Farther away there is less of it: first every other small thing goes, then all of them and every other of the rest, and those that stay are a little larger.
    float away = distance(c.cameraPosition, s.position), half_ = 1.0f - smoothstep(Near * 0.9f, Near * 1.1f, away), none = 1.0f - smoothstep(Far * 0.9f, Far * 1.1f, away);
    bool odd = (c.index & 1u) == 1u;
    if (!carries(c)) l.alpha *= odd ? half_ : none;
    else if (kind != 3u && kind != 4u && kind != 8u) { if (odd) l.alpha *= none; else l.scale *= 1.0f + 0.35f * (1.0f - none); }
    // Nothing small flies into somebody's eye.
    if (!carries(c)) l.scale *= saturate(away * 0.6f - 0.35f);
    if (l.alpha <= 0.004f) l.visible = false;
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
