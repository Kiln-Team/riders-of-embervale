// The air a pegasus moves with its wings, and what that air takes along: mist, feathers, dust off the ground.
//
// What is pressed away or torn loose is left behind in the world, but not at once: it keeps a share of the flight's speed, or a beat at 20 m/s
// would be behind the camera before anybody saw it. The flight's speed comes from code, in the number "speed" of the effect: metres per second / 4
// (src/AirBursts.cs). So "speed" doesn't mean here what its name says, and the block's own speed is not used.
//
//   user0: what it is (below), share of the flight's speed it keeps, strength and fineness of the swirl
//   user1: lowest and highest speed of its own in metres per second; two more by what it is
//
//   0 PRESS    under both wings, down and outward          user1.zw: from how far out on the wing to how far, metres
//   1 RING     flat out to all sides, below the body       user1.zw: radius it begins with, how much it sinks, metres per second
//   2 FEATHER  out of the wings, sails down                user1.zw: from how far out on the wing to how far, metres
//   3 SHEET    off the top of both wings, backwards        user1.zw: from how far out on the wing to how far, metres
//   4 ASIDE    off the ground under a low flight, to both sides; here the effect stands on the ground, turned the way the flight goes, and
//              "speed" is what it is everywhere else       user1.zw: lowest and highest throw in degrees above the ground
#include "kiln_hooks.hlsl"

static const float PRESS = 0.0f, RING = 1.0f, FEATHER = 2.0f, SHEET = 3.0f;
// Where the wings are, in the animal's own axes, metres over its feet and ahead of them.
static const float WING_HIGH = 1.75f, WING_AHEAD = 0.35f;

bool is(KilnContext c, float what) { return abs(c.user0.x - what) < 0.5f; }

void leave(inout KilnSprite s, KilnContext c)
{
    float3 right = kiln_rotate(c.rotation, float3(1.0f, 0.0f, 0.0f));
    float3 up = kiln_rotate(c.rotation, float3(0.0f, 1.0f, 0.0f));
    float3 ahead = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f));
    float own = kiln_random_range(s, c.user1.x, c.user1.y);
    float side = kiln_random(s) < 0.5f ? -1.0f : 1.0f;
    float3 flight = ahead * (min(c.play.speed, 16.0f) * 4.0f * c.user0.y);
    s.aux = side;

    if (is(c, RING)) {
        float around = kiln_random_range(s, 0.0f, 6.2831853f);
        float3 way = right * cos(around) + ahead * sin(around);
        s.position = c.origin + up * 0.45f + way * c.user1.z;
        s.velocity = way * own - up * c.user1.w + flight;
        return;
    }
    if (c.user0.x > 3.5f) {
        // ASIDE: dust and grass, by the block's own speed.
        float far = length(s.velocity);
        float lift = radians(kiln_random_range(s, c.user1.z, c.user1.w));
        float3 flat_ = normalize(float3(right.x, 0.0f, right.z) + float3(0.0f, 0.0f, 1.0e-4f));
        float3 along = float3(-flat_.z, 0.0f, flat_.x);
        float drift = kiln_random_range(s, -0.25f, 0.45f);
        s.position = c.origin + flat_ * side * kiln_random_range(s, 0.2f, 1.5f) + along * kiln_random_range(s, -1.6f, 1.6f) + float3(0.0f, 0.03f, 0.0f);
        s.velocity = ((flat_ * side + along * drift) * cos(lift) + float3(0.0f, sin(lift), 0.0f)) * far;
        s.aux = c.origin.y;
        return;
    }
    float out_ = lerp(c.user1.z, c.user1.w, sqrt(kiln_random(s)));
    float3 at = c.origin + up * WING_HIGH + right * (side * out_) + ahead * (WING_AHEAD + kiln_random_range(s, -0.55f, 0.40f));
    if (is(c, PRESS)) {
        // The outer wing is the faster one.
        s.position = at - up * kiln_random_range(s, 0.0f, 0.7f);
        s.velocity = flight - up * (own * (0.55f + 0.45f * out_ / max(c.user1.w, 0.1f))) + right * (side * own * kiln_random_range(s, 0.10f, 0.45f));
    } else if (is(c, FEATHER)) {
        s.position = at;
        s.velocity = flight + right * (side * own) + up * kiln_random_range(s, -0.8f, 1.2f);
        s.spin = kiln_random_range(s, -1.4f, 1.4f);
    } else {
        s.position = at + up * 0.18f;
        s.velocity = flight + up * own + right * (side * own * 0.35f);
    }
}

void drift(inout KilnSprite s, KilnContext c)
{
    if (c.user0.z > 0.0f)
        s.velocity += (kiln_curl(s.position * c.user0.w, s.age) + c.wind * 0.25f) * (c.user0.z * c.dt);
    if (is(c, PRESS)) {
        // What is pressed down curls up again outside the tip.
        float3 right = kiln_rotate(c.rotation, float3(1.0f, 0.0f, 0.0f));
        s.velocity += right * (s.aux * 5.0f * c.dt) + float3(0.0f, 7.0f * smoothstep(0.10f, 0.55f, c.t) * c.dt, 0.0f);
    } else if (is(c, FEATHER)) {
        // It sails from side to side and never falls like a stone.
        float swing = s.age * 3.4f + s.life * 17.0f;
        s.velocity += float3(cos(s.life * 9.0f), 0.0f, sin(s.life * 9.0f)) * (cos(swing) * 4.2f * c.dt);
        s.velocity.y = max(s.velocity.y, -1.1f - 0.35f * sin(swing * 2.0f));
    } else if (c.user0.x > 3.5f && s.position.y < s.aux) {
        s.position.y = s.aux;
        s.velocity = float3(s.velocity.x * 0.45f, abs(s.velocity.y) * 0.25f, s.velocity.z * 0.45f);
        s.spin *= 0.35f;
    }
}

void vary(inout KilnLook l, KilnSprite s, KilnContext c)
{
    // No two alike. A feather keeps nearly its size and rocks as it sails.
    float own = frac(abs(s.life * 41.7f) + 0.13f);
    if (is(c, FEATHER)) {
        l.scale *= 0.80f + 0.45f * own;
        l.roll += 0.55f * sin(s.age * 3.4f + s.life * 17.0f);
        return;
    }
    l.scale *= 0.62f + 0.76f * own;
    l.alpha *= 0.70f + 0.30f * frac(own * 7.3f);
}

#define KILN_SPAWN leave
#define KILN_UPDATE drift
#define KILN_DRAW vary
#include "kiln_hooks_main.hlsl"
