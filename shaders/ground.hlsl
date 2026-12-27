// Dust, dirt and pebbles thrown off the ground by a hoof, a body or a blow.
//
// The effect hangs on a joint of the horse, and a hoof's joint points forward and down: the block's own "up" would shoot into the earth.
// So these hooks throw in the world's axes. What the block says stays in force otherwise: count, life, speed, gravity, drag, curves.
//
//   user0: lowest and highest throw in degrees above the ground, how far the ground lies below the joint, radius of the patch it leaves
//   user1: strength and fineness of the swirl, how much the dirt goes backwards (0 all round, 1 only behind), bounce (0 none)
#include "kiln_hooks.hlsl"

void throw_up(inout KilnSprite s, KilnContext c)
{
    float speed = length(s.velocity);
    // The joint's own y lies ahead of the hoof, 14 to 33 degrees outward. Upright or unknown: no direction, all round.
    float3 ahead = kiln_rotate(c.rotation, float3(0.0f, 1.0f, 0.0f));
    float flat_ = length(ahead.xz);
    float around = kiln_random_range(s, -3.14159265f, 3.14159265f);
    float back = flat_ > 0.35f ? saturate(c.user1.z) : 0.0f;
    float2 way = float2(cos(around * (1.0f - back)), sin(around * (1.0f - back)));   // x: behind the hoof
    float2 behind = flat_ > 0.35f ? -ahead.xz / flat_ : float2(1.0f, 0.0f);
    float2 side = float2(-behind.y, behind.x);
    float2 out_ = behind * way.x + side * way.y;

    float up = radians(kiln_random_range(s, c.user0.x, c.user0.y));
    float ground = c.origin.y - c.user0.z * c.scale;
    float r = c.user0.w * c.scale * sqrt(kiln_random_range(s, 0.12f, 1.0f));
    s.position = float3(c.origin.x + out_.x * r, ground + 0.01f, c.origin.z + out_.y * r);
    s.velocity = float3(out_.x * cos(up), sin(up), out_.y * cos(up)) * speed;
    s.aux = ground;
}

void fly(inout KilnSprite s, KilnContext c)
{
    if (c.user1.x > 0.0f)
        s.velocity += (kiln_curl(s.position * c.user1.y, s.age) + c.wind * 0.25f) * c.user1.x * c.dt;
    // Clods come to rest where the ground was. On a slope they are a little over or under it, for a moment.
    if (c.user1.w > 0.0f && s.position.y < s.aux && s.velocity.y < 0.0f) {
        s.position.y = s.aux;
        s.velocity = float3(s.velocity.x * 0.45f, -s.velocity.y * c.user1.w, s.velocity.z * 0.45f);
        s.spin *= 0.35f;
    }
}

void vary(inout KilnLook l, KilnSprite s, KilnContext c)
{
    // No two alike: half to one and a half times the size, some thinner. The spin's sign and size belong to the particle for life.
    float own = frac(abs(s.life * 41.7f) + 0.13f);
    l.scale *= 0.62f + 0.76f * own;
    l.alpha *= 0.70f + 0.30f * frac(own * 7.3f);
}

#define KILN_SPAWN throw_up
#define KILN_UPDATE fly
#define KILN_DRAW vary
#include "kiln_hooks_main.hlsl"
