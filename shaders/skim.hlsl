// What a dragon who flies low drives off the ground and the water (blocks/dragon-low.vfx.json): two wakes of dust, torn grass and leaves, the two walls of a trough of spray, the line a wing cuts into the water, and the
// ground blown bare under a slow stroke. The block says what a piece looks like, how long it lives, how it slows down and falls; here is where it starts and which way it goes.
//
// Each play is good for a few metres of her way, a little ahead of her, on the ground, its forward along her way. The code says with it (src/Dragon/Own/OwnWash.cs):
//   number0        her speed, metres a second
//   number1        how hard: 1 as low and fast as it takes for all of it
//   number2, 3     how much higher or lower the ground is to her left and to her right, metres
//   number4        so many metres to each side of the middle that is, and there the wakes run
//   number5        how much grows there, 0 to 1
//   number6, 7     how much there is of it on the left and on the right; 0 none
//
//   user0.x  0 on both sides of her way, 1 all round the place, 2 on the place itself, along her way
//   user0.y  outwards, metres a second at its fastest; user0.z upwards; user0.w so much of her speed goes along with it
//   user1.x  0, 2: how wide the line is, metres; below 0: all of the ground between the two. 1: from so far out
//   user1.y  1: to so far out. 0, 2: metres over the ground it begins at the most
//   user1.z  1: only as much of it as grows there
//   user1.w  its alpha before the eye: within so many metres of the camera there is none, and all of it at twice that and two metres more
#include "kiln_hooks.hlsl"

static const float Pi = 3.14159265f;
// The metres of her way that one play is for: at least so many, and else as far as she comes until the next (OwnWash.Every, Often). A little more, so that no gap shows.
static const float EVERY = 6.0f, OFTEN = 0.13f, OVER = 1.25f;

bool kind(KilnContext c, float what) { return abs(c.user0.x - what) < 0.5f; }
float hard(KilnContext c) { return max(c.numbers0.y, 0.0f); }
float aside(KilnContext c) { return max(c.numbers1.x, 1.0f); }
float beside(KilnContext c, float side) { return side < 0.0f ? c.numbers1.z : c.numbers1.w; }

// The ground so far to the right of the middle: a straight line from there to each side.
float land(KilnContext c, float x) { return (x < 0.0f ? c.numbers0.z : c.numbers0.w) * min(abs(x) / aside(c), 1.5f); }

void throws(inout KilnSprite s, KilnContext c)
{
    float speed = c.numbers0.x, side = (c.index & 1u) == 0u ? -1.0f : 1.0f, much = hard(c);
    float3 z = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f)), x = kiln_rotate(c.rotation, float3(1.0f, 0.0f, 0.0f));
    float4 r = float4(kiln_random(s), kiln_random(s), kiln_random(s), kiln_random(s));
    float2 at;                              // to the right, ahead
    float2 out_;
    if (kind(c, 1.0f)) {
        float a = 2.0f * Pi * r.x;
        out_ = float2(cos(a), sin(a));
        at = out_ * lerp(c.user1.x, c.user1.y, sqrt(r.y)) * c.scale;
    } else {
        float along = max(EVERY, OFTEN * speed) * OVER * (r.x - 0.5f);
        if (kind(c, 0.0f)) {
            much *= beside(c, side);
            at = float2(side * (c.user1.x < 0.0f ? aside(c) * (0.1f + 0.9f * r.y) : max(aside(c) + c.user1.x * (r.y - 0.5f), 0.5f)), along);
            out_ = float2(side, 0.0f);
        } else {
            at = float2(c.user1.x * (r.y - 0.5f), along);
            out_ = float2(side * r.w, 0.0f);
        }
    }
    float wanted = c.user1.z > 0.5f ? c.numbers1.y : 1.0f;
    s.alive = much > 0.02f && kiln_random(s) < wanted * saturate(0.2f + 0.8f * much);
    float lift = kind(c, 1.0f) ? 0.2f : c.user1.y * r.z;
    s.position = c.origin + x * at.x + z * at.y + float3(0.0f, land(c, at.x) + lift + 0.06f, 0.0f);
    float push = 0.45f + 0.55f * saturate(much);
    s.velocity = (x * out_.x + z * out_.y) * (c.user0.y * push * kiln_random_range(s, 0.45f, 1.0f)) + z * (speed * c.user0.w * kiln_random_range(s, 0.7f, 1.0f));
    s.velocity.y += c.user0.z * push * kiln_random_range(s, 0.35f, 1.0f);
    s.aux = 0.55f + 0.45f * saturate(much);
}

void show(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float deep = dot(s.position - c.cameraPosition, c.cameraForward), wide = max(l.scale.x, l.scale.y);
    l.scale *= 0.75f + 0.25f * s.aux;
    l.alpha *= s.aux * smoothstep(c.user1.w, 2.0f * c.user1.w + 2.0f, deep);
    // A piece as big as the picture is a fog before the eye, and dear: it is felt in the frame time and hardly seen.
    // And close by one piece hides the next: there half of them do, each a little thicker. From 44 m on, where her rider has them, it is all.
    if (wide > 1.0f) {
        float all_ = smoothstep(20.0f, 44.0f, deep);
        l.alpha *= 1.0f - smoothstep(0.40f, 0.82f, wide / max(deep, 0.5f));
        l.alpha *= lerp(1.25f, 1.0f, all_) * saturate((1.15f * lerp(0.42f, 1.0f, all_) - frac(c.index * 0.618034f)) / 0.15f);
    }
    l.visible = l.visible && l.alpha > (wide > 1.0f ? 0.035f : 0.004f);
}

#define KILN_SPAWN throws
#define KILN_DRAW show
#include "kiln_hooks_main.hlsl"
