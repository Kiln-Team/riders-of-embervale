// Fire that gathers in a dragon's mouth and throat while her rider holds it back.
//
// Both effects ride along with her joint: every piece's place is worked out from the joint's, so nothing stays behind however fast she flies.
// The code (src/Dragon/Show/DragonCharge.cs) moves them and tells them two numbers at every picture:
//   number0  how far she is: 0 to 1 until she can fire, 1 to 2 until all of it is there, on to 3 just after that, and 3 for as long as it is held
//   number1  0 while it is held; seconds since she let it go, or minus the seconds since it was broken off
// How bright all of it is, the light too, is the effect's "brightness", and that comes from the code as well.
//
// In the jaws the effect's up is the way her fire goes. On the neck the effect is turned as the joint is: -x runs on to her head, -y out of her throat.
//
//   user0.x  0 an ember drawn in, 1 a glow in the jaws, 2 a flame between the teeth, 3 a spark, 4 smoke, 5 a glow on her neck
//   user0.y  ember: from how many metres. Glow in the jaws: so many metres ahead. Glow on her neck: so many metres on to her head
//   user0.z  ember: how wide the cone it comes from (radians, from its middle). Glow in the jaws: 1 if there is none before she can fire. On her neck: metres out of the joint
//   user0.w  on her neck: metres it stands before the joint, seen from the camera, so that it lies on her skin and not in it
//   user1.x  ember: turns it makes on its way. On her neck: 0 to 1, how late it lights up
#include "kiln_hooks.hlsl"

static const float DimsFor = 0.25f;     // as DragonCharge.Dims: the glow is gone so many seconds after it ended
static const float SmokesFor = 1.1f;    // as DragonCharge.SmokesFor: and the smoke
static const float Cheek = 0.45f;       // metres from the middle of her mouth to its corners

float4 own(KilnSprite s)                // as in embers.hlsl: four numbers that stay the particle's own
{
    uint4 h = asuint(s.aux) + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}

// 1 at the moment she can fire and at the moment all of it is there, and soon nothing again
float flares(float far) { return far < 1.0f ? 0.0f : far < 2.0f ? exp((1.0f - far) * 8.0f) : exp((2.0f - far) * 3.5f); }
float left(float ended) { return 1.0f - saturate(abs(ended) / DimsFor); }

struct Jaws { float3 way, side, over; };
Jaws jaws(KilnContext c)
{
    Jaws j;
    j.way = kiln_rotate(c.rotation, float3(0.0f, 1.0f, 0.0f));
    j.side = normalize(cross(j.way, abs(j.way.y) < 0.95f ? float3(0.0f, 1.0f, 0.0f) : float3(1.0f, 0.0f, 0.0f)));
    j.over = cross(j.side, j.way);
    return j;
}

// Where a piece is, so many seconds old, in metres from the joint of a dragon in full size.
float3 from(KilnContext c, Jaws j, float4 r, float age, float life)
{
    float kind = c.user0.x, ended = c.numbers0.y, t = saturate(age / life);
    if (kind < 0.5f) {                  // slowly at first, round the way in, and fast between her teeth
        float open = c.user0.z * sqrt(r.z), still = 1.0f - pow(t, 2.2f), turn = 6.2831853f * (r.y + c.user1.x * t * t);
        float far = c.user0.y * lerp(0.5f, 1.0f, r.x);
        return j.way * (0.3f + cos(open) * far * still) + (j.side * cos(turn) + j.over * sin(turn)) * sin(open) * far * pow(still, 1.25f);
    }
    if (kind < 2.5f) {                  // out at the corners of her mouth, up and back along her cheek; forward when she lets it go
        float side = r.x < 0.5f ? -1.0f : 1.0f, high = 0.7f + 0.8f * r.z;
        return j.way * (lerp(-0.75f, 0.7f, r.y) - (1.0f * age + 2.4f * age * age) * high + max(ended, 0.0f) * 13.0f * r.w)
             + j.side * side * (Cheek + 1.7f * age) + j.over * (0.1f + (2.2f * age + 3.0f * age * age) * high);
    }
    if (kind < 3.5f) {                  // thrown out all round, and with the fire when she lets it go
        float turn = 6.2831853f * r.y;
        float3 aside = j.side * cos(turn) + j.over * (0.5f + sin(turn)) + j.way * (ended > 0.0f ? 2.5f : r.z - 0.6f);
        return normalize(aside) * (0.35f + lerp(8.0f, 18.0f, r.x) * (1.0f - exp(-3.2f * age)) / 3.2f) - float3(0.0f, 2.5f * age * age, 0.0f);
    }
    return j.way * (lerp(-0.3f, 0.6f, r.x) - (1.2f * age + 1.6f * age * age)) + j.side * (r.y - 0.5f) * (1.0f + 1.8f * age) + float3(0.0f, 0.4f + 2.3f * age, 0.0f);
}

void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s);
    float4 r = own(s);
    float kind = c.user0.x, far = c.numbers0.x, ended = c.numbers0.y, share = 1.0f;
    if ((kind > 0.5f && kind < 1.5f) || kind > 4.5f) return;
    if (kind < 0.5f) share = ended != 0.0f ? 0.0f : far < 1.0f ? lerp(0.12f, 0.3f, far) : lerp(0.55f, 1.0f, saturate(far - 1.0f));
    else if (kind < 2.5f) share = ended != 0.0f || far < 1.0f ? 0.0f : max(far < 2.0f ? lerp(0.25f, 0.55f, far - 1.0f) : 1.0f, saturate(flares(far) * 1.5f));
    else if (kind < 3.5f) share = ended > 0.0f ? step(ended, 0.12f) : ended < 0.0f ? 0.0f : saturate(flares(far) * 2.2f - 0.3f);
    else share = ended < 0.0f && ended > -0.4f ? 1.0f : 0.0f;
    if (kiln_random(s) >= share) { s.alive = false; return; }
    s.position = c.origin + from(c, jaws(c), r, 0.0f, s.life) * c.scale;
}

void flow(inout KilnSprite s, KilnContext c)
{
    float kind = c.user0.x;
    if (kind > 4.5f) {
        float3 middle = c.origin + kiln_rotate(c.rotation, float3(-c.user0.y, -c.user0.z, 0.0f)) * c.scale;
        float3 to = c.cameraPosition - middle;
        s.position = middle + to / max(length(to), 0.01f) * c.user0.w * c.scale;
        s.velocity = float3(0.0f, 0.0f, 0.0f);
        return;
    }
    Jaws j = jaws(c);
    if (kind > 0.5f && kind < 1.5f) {
        s.position = c.origin + j.way * c.user0.y * c.scale;
        s.velocity = float3(0.0f, 0.0f, 0.0f);
        return;
    }
    float4 r = own(s);
    float3 now = from(c, j, r, s.age, s.life);
    s.position = c.origin + now * c.scale;
    // only for the way a piece is drawn along: its place doesn't come from it
    s.velocity = (now - from(c, j, r, max(s.age - 0.01f, 0.0f), s.life)) * 100.0f * c.scale;
}

void glow(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float4 r = own(s);
    float kind = c.user0.x, far = c.numbers0.x, ended = c.numbers0.y, flare = ended == 0.0f ? flares(far) : ended > 0.0f ? exp(-ended * 12.0f) : 0.0f;
    float most = saturate(far - 1.0f), still = left(ended);
    // coals, then fire, then nearly white
    float3 heat = far < 1.0f ? lerp(float3(0.62f, 0.24f, 0.16f), float3(0.85f, 0.5f, 0.4f), far) : lerp(float3(1.0f, 0.95f, 0.9f), float3(1.1f, 1.3f, 1.6f), most);
    if (kind > 3.5f && kind < 4.5f) {   // smoke is no light: the brightness of the rest doesn't count for it
        l.color /= max(c.play.brightness, 0.001f);
        l.alpha *= saturate((SmokesFor + ended) * 5.0f);
        l.scale *= 0.7f + 0.6f * r.z;
        return;
    }
    l.alpha *= still;
    if (kind > 4.5f) {
        // It lies on the side of her throat: from above and behind her own neck is before it.
        float3 to = c.cameraPosition - c.origin;
        float seen = smoothstep(-0.6f, 0.2f, dot(to / max(length(to), 0.01f), kiln_rotate(c.rotation, float3(0.0f, -1.0f, 0.0f))));
        float lit = far < 1.0f ? smoothstep(c.user1.x * 0.7f, c.user1.x * 0.7f + 0.3f, far) : 1.0f;     // it climbs up her throat
        float wave = 0.8f + 0.2f * sin(s.age * 9.0f - c.user1.x * 5.0f) + 0.1f * kiln_noise(float3(s.age * 8.0f, c.user1.x * 30.0f, 0.0f));
        l.color *= heat * wave;
        l.scale *= lerp(0.75f, 1.0f, most) * (0.95f + 0.05f * wave) + 0.15f * flare;
        l.alpha *= lit * seen;
        if (l.alpha <= 0.003f) l.visible = false;
        return;
    }
    if (kind > 0.5f && kind < 1.5f) {
        float flicker = 0.86f + 0.14f * kiln_noise(float3(s.age * 11.0f, r.x * 40.0f, 0.0f));
        float wide = far < 1.0f ? lerp(0.22f, 0.4f, far) * (1.0f - c.user0.z) : far < 2.0f ? lerp(0.6f, 0.85f, most) : 1.05f;
        l.scale *= (wide + 0.3f * flare) * flicker;
        l.color *= heat * flicker;
        if (wide <= 0.0f) l.visible = false;
        return;
    }
    l.color *= heat;
    if (kind < 0.5f) {
        l.scale *= 0.6f + 0.8f * r.z;
        l.alpha *= saturate(s.age * 6.0f);
        return;
    }
    if (kind < 2.5f) l.scale *= (0.75f + 0.5f * r.w) * ((far < 2.0f ? lerp(0.7f, 0.85f, most) : 1.1f) + 0.6f * flare);
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW glow
#include "kiln_hooks_main.hlsl"
