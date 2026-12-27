// What the water does around an animal that swims: one effect for all of them, on the surface over its feet.
//
// The effect rides along with the animal, but whatever it lays stays where it was laid: in the world, on the water. How much there is of what goes by the
// speed and the turn, and those come from the code at every picture (src/SwimWater.cs), as the rest of what only one animal can know:
//   number0  metres per second it goes, as this screen draws it
//   number1  how hard it turns: -1 left to 1 right
//   number2  half its width where the water touches it, in metres
//   number3  metres from its middle ahead to its chest
//   number4  metres from its middle back to its rump, or to the end of a tail that swims
//   number5  how much of all this the player wants to see: 0 to 1
//   number6  how hard it pushes now, 0 to 1; below 0 with its left side. Nothing between two pushes
//   number7  metres from its middle ahead to where it pushes; as far back as number4 or further, it is the tail and in the middle
//
//   user0.x  0 a ring at rest, 1 a line of the wake, 2 foam pushed ahead of the chest, 3 a drop off the chest, 4 mist off the chest, 5 foam behind it, 6 the swirl of a push
//   user0.y  how strong it is when it swims slowly, against 1 when it is fast
//   user0.z  metres it lies over the water: whatever lies flat would else flicker with it
#include "kiln_hooks.hlsl"

static const float Still = 0.5f, Swims = 1.5f;      // m/s: under the first it rests, from the second on it swims
static const float Quick = 4.5f, Fast = 8.0f;       // m/s: between these two it begins to foam

float swims(KilnContext c) { return smoothstep(Still, Swims, c.numbers0.x); }
float quick(KilnContext c) { return smoothstep(Quick, Fast, c.numbers0.x); }
// Which side the water is thrown to in a turn: 1 for all of the outer side, 0 on a straight way.
float outer(KilnContext c, float side) { return saturate(-side * c.numbers0.y) * smoothstep(1.0f, 4.0f, c.numbers0.x); }

struct Way { float3 ahead, right; };
Way way(KilnContext c)
{
    Way w;
    float3 a = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f));
    w.ahead = normalize(float3(a.x, 0.0f, a.z) + float3(0.0f, 0.0f, 1e-5f));
    w.right = float3(w.ahead.z, 0.0f, -w.ahead.x);
    return w;
}
float yaw(float3 to) { return atan2(to.x, to.z); }

void begin(inout KilnSprite s, KilnContext c)
{
    float kind = c.user0.x, speed = c.numbers0.x, wide = c.numbers0.z, chest = c.numbers0.w, tail = c.numbers1.x;
    float slowly = swims(c) * lerp(c.user0.y, 1.0f, quick(c)), share = slowly;
    float side = kiln_random(s) < 0.5f ? -1.0f : 1.0f;
    Way w = way(c);
    float3 at = float3(0.0f, 0.0f, 0.0f), goes = at;
    float keeps = kiln_random_range(s, -3.14159265f, 3.14159265f);          // which way the picture lies
    float edge = 0.0f;                                                      // how far out in the band it lies

    if (kind < 0.5f) share = 1.0f - smoothstep(0.35f, 1.1f, speed);
    else if (kind < 1.5f) {
        side = (c.index & 1u) != 0u ? 1.0f : -1.0f;                         // by turns, so that neither line has holes
        // Straight aside. How its piece of the crest lies follows from that and from its speed (lay): it bends as the water slows it.
        at = w.ahead * (chest * 0.45f + kiln_random_range(s, -0.25f, 0.1f)) + w.right * side * (wide * 0.9f + kiln_random_range(s, -0.05f, 0.07f));
        goes = w.right * side * (0.25f + min(0.42f * speed, 1.9f)) * kiln_random_range(s, 0.94f, 1.06f);
        keeps = kiln_random_range(s, -0.12f, 0.12f);
        // A fast one leaves a band of foam and no lines, and even a slow one's crest has gaps.
        share *= (1.0f - 0.5f * outer(c, -side)) * (1.0f - smoothstep(4.5f, 8.5f, speed)) * 0.85f;
    }
    else if (kind < 2.5f) {
        float throws = max(outer(c, -1.0f), outer(c, 1.0f));
        if (kiln_random(s) < throws) side = c.numbers0.y > 0.0f ? -1.0f : 1.0f;
        float around = side * radians(kiln_random_range(s, 5.0f, 100.0f));
        at = w.ahead * (chest - wide * 0.8f + cos(around) * wide * 0.85f) + w.right * sin(around) * wide * 1.05f;
        // On a straight way it stays close to the body, and falls behind into the band; in a turn it is thrown far.
        goes = w.right * sin(around) * (0.35f + lerp(0.09f, 0.17f, throws) * speed);        // ahead: drift
    }
    else if (kind < 4.5f) {
        float throws = max(outer(c, -1.0f), outer(c, 1.0f));
        if (kiln_random(s) < throws) side = c.numbers0.y > 0.0f ? -1.0f : 1.0f;
        share = max(quick(c), throws * 0.8f);
        float up = kiln_random_range(s, 0.5f, 1.0f), far = kiln_random_range(s, 0.35f, 1.0f), pace = min(speed, 13.0f);
        at = w.ahead * (chest - wide * kiln_random_range(s, 0.0f, 0.9f)) + w.right * side * wide * kiln_random_range(s, 0.5f, 1.0f);
        float more = 1.0f + 0.6f * outer(c, side), drops = kind < 3.5f ? 1.0f : 0.55f;
        goes = w.ahead * speed * kiln_random_range(s, 0.6f, 0.95f) + (w.right * side * far * (0.8f + 0.24f * pace) + float3(0.0f, up * (1.2f + 0.24f * pace), 0.0f)) * more * drops;
        if (kind > 3.5f) at += float3(0.0f, 0.1f, 0.0f);
    }
    else if (kind < 5.5f) {
        share = quick(c);
        // Most of it in the middle, and little to the sides: one band without an edge.
        float across = (kiln_random(s) + kiln_random(s) + kiln_random(s)) * 1.2f - 1.8f;
        edge = saturate(abs(across));
        at = w.ahead * lerp(chest * 0.3f, -tail, kiln_random(s)) + w.right * across * wide * 1.15f;
        goes = w.right * across * (0.22f + 0.045f * speed) + w.ahead * speed * 0.05f;
        keeps = yaw(w.ahead) + kiln_random_range(s, -0.45f, 0.45f) + (kiln_random(s) < 0.5f ? 3.14159265f : 0.0f);      // drawn out along its way
    }
    else {
        float push = c.numbers1.z, where = c.numbers1.w;
        share = abs(push);
        side = where <= -tail * 0.98f ? 0.0f : push < 0.0f ? -1.0f : 1.0f;
        at = w.ahead * (where + kiln_random_range(s, -0.15f, 0.15f)) + w.right * (side * wide * 0.8f + kiln_random_range(s, -0.12f, 0.12f));
        goes = -w.ahead * 0.35f + w.right * side * 0.25f;                   // it is pushed back
        s.spin = (push < 0.0f ? -1.0f : 1.0f) * kiln_random_range(s, 1.4f, 2.4f);
    }
    if (kiln_random(s) >= share * saturate(c.numbers1.y)) { s.alive = false; return; }

    s.position = c.origin + (at + float3(0.0f, c.user0.z + 0.012f * kiln_random(s), 0.0f));
    s.velocity = goes;
    s.aux = keeps;
    if (kind < 5.5f) { s.roll = min(speed, 60.0f) + 64.0f * floor(edge * 15.0f); s.spin = 0.0f; }     // the roll isn't needed (lay): it keeps the speed it was laid at, and the edge
}

void drift(inout KilnSprite s, KilnContext c)
{
    float kind = c.user0.x;
    if (kind > 2.5f && kind < 4.5f) {
        if (s.velocity.y < 0.0f && s.position.y < c.origin.y) s.alive = false;      // back in the water
        return;
    }
    // On the water, and the water holds it.
    s.velocity *= exp(-c.dt * (kind > 0.5f && kind < 1.5f ? 1.1f : 0.7f));
    if (kind > 1.5f && kind < 2.5f) {           // the wave at the chest goes along with the animal, and slides back along its sides as it gets old
        Way w = way(c);
        s.velocity = w.right * dot(s.velocity, w.right) + w.ahead * c.numbers0.x * (1.0f - c.t);
    }
    if (kind > 5.5f) s.aux += s.spin * c.dt * (1.0f - 0.6f * c.t);
}

void lay(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float kind = c.user0.x, wide = c.numbers0.z, own = frac(abs(s.aux) * 7.31f + s.life * 3.17f), edge = floor(s.roll / 64.0f), laid = s.roll - 64.0f * edge;
    edge /= 15.0f;
    if (kind > 2.5f && kind < 4.5f) {                                       // these face the camera, as the block says
        l.scale *= kind < 3.5f ? 0.7f + 0.6f * own : (0.6f + 0.5f * own) * (0.6f + wide);
        l.roll = kind < 3.5f ? 0.0f : own * 6.2831853f;                     // a drop points the way it flies
        return;
    }
    // Flat on the water. Kiln turns the picture with the animal: what was laid must not turn with it.
    l.roll = s.aux - yaw(way(c).ahead);
    if (kind < 0.5f) { l.scale *= 0.45f + wide; return; }
    if (kind < 1.5f) {
        // A piece of the crest, along the line that it and its neighbours make by now. The picture's crisp side is its right one: to the outside.
        float side = (c.index & 1u) != 0u ? 1.0f : -1.0f;
        float3 aside = normalize(s.velocity + float3(0.0f, 0.0f, 1e-5f)), on = float3(-aside.z, 0.0f, aside.x) * side;
        l.roll = yaw((on * max(laid, 0.4f) - s.velocity) * side) + s.aux - yaw(way(c).ahead);
        // About as long as it is to the next one of its side, 9 a second for each, but no two alike: so it is broken, and hangs together all the same.
        l.scale.y *= max(1.0f, laid * 0.42f) * (0.8f + 0.8f * own);
        l.scale.x *= (0.5f + 0.3f * wide) * (0.75f + 0.5f * frac(own * 5.3f));
        // Gone a body and a half behind the shoulder.
        float behind = s.age * max(laid, 0.4f) / (1.5f * clamp(c.numbers0.w + c.numbers1.x, 1.8f, 3.4f));
        l.alpha *= saturate(1.0f - behind) * saturate(1.15f - behind) * (0.45f + 0.55f * frac(own * 9.7f)) * lerp(0.3f, 1.0f, smoothstep(0.05f, 0.5f, kiln_noise(s.position * 1.7f))) * (1.0f + 0.7f * outer(c, side));
        return;
    }
    l.scale *= (0.75f + 0.5f * own) * (0.35f + 1.1f * wide);
    if (kind < 2.5f) {
        float fast = smoothstep(2.0f, 8.0f, laid), throws = max(outer(c, -1.0f), outer(c, 1.0f));
        l.scale *= lerp(0.8f, 1.15f, fast);
        // The older, the farther behind and from its neighbours: before it lies alone it is drawn out and gone, but for the water a turn throws.
        l.alpha *= lerp(0.55f, 1.0f, fast) * lerp((1.0f - c.t) * (1.0f - c.t), 1.0f, throws);
        l.scale.y *= 1.0f + 0.09f * laid * c.t;
    }
    else if (kind < 5.5f) {
        // To its sides the band is thin, and in smaller shreds.
        l.scale *= 1.4f - 0.7f * edge;
        l.scale.y *= 1.0f + 0.07f * laid;
        l.alpha *= 1.0f - 0.75f * edge;
    }
}

#define KILN_SPAWN begin
#define KILN_UPDATE drift
#define KILN_DRAW lay
#include "kiln_hooks_main.hlsl"
