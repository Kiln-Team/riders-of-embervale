// Earth thrown one way: what a digging animal shovels out behind it. As ground.hlsl, but the way is the effect's own +z, laid level, so it holds
// however the body leans; and the effect lies on the ground itself.
//
//   user0: lowest and highest throw in degrees over the ground, half the width of the fan and where its middle points, in degrees from ahead (180: behind)
//   user1: strength and fineness of the swirl, radius of the patch it leaves, bounce (0 none)
#include "kiln_hooks.hlsl"

void throw_out(inout KilnSprite s, KilnContext c)
{
    float speed = length(s.velocity);
    float3 z = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f));
    float flat_ = length(z.xz);
    float2 ahead = flat_ > 0.05f ? z.xz / flat_ : float2(0.0f, 1.0f);
    float at = radians(c.user0.w + kiln_random_range(s, -1.0f, 1.0f) * c.user0.z);
    float2 way = ahead * cos(at) + float2(ahead.y, -ahead.x) * sin(at);
    float up = radians(kiln_random_range(s, c.user0.x, c.user0.y));
    float a = kiln_random_range(s, -3.14159265f, 3.14159265f), r = c.user1.z * c.scale * sqrt(kiln_random(s));
    s.position = c.origin + float3(cos(a) * r, 0.01f, sin(a) * r);
    s.velocity = float3(way.x * cos(up), sin(up), way.y * cos(up)) * speed;
    s.aux = c.origin.y;
}

void fly(inout KilnSprite s, KilnContext c)
{
    if (c.user1.x > 0.0f)
        s.velocity += (kiln_curl(s.position * c.user1.y, s.age) + c.wind * 0.25f) * c.user1.x * c.dt;
    if (c.user1.w > 0.0f && s.position.y < s.aux && s.velocity.y < 0.0f) {
        s.position.y = s.aux;
        s.velocity = float3(s.velocity.x * 0.45f, -s.velocity.y * c.user1.w, s.velocity.z * 0.45f);
        s.spin *= 0.35f;
    }
}

void vary(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float own = frac(abs(s.life * 41.7f) + 0.13f);
    l.scale *= 0.62f + 0.76f * own;
    l.alpha *= 0.70f + 0.30f * frac(own * 7.3f);
}

#define KILN_SPAWN throw_out
#define KILN_UPDATE fly
#define KILN_DRAW vary
#include "kiln_hooks_main.hlsl"
