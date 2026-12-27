// The looks of the fight with the wild dragon: earth, dust and fire that keep a time and a way of their own (blocks/dragon.vfx.json; what each number means to the code: out/dragon/fight2/LOOKS.md).
//
// What the code tells a running effect:
//   number0        seconds. A sign: until the blow; below 0: broken off. A swing: how long the wing or the tail is on its way. What burns: how long. 0: what the block says
//   number1..7     how much higher the ground lies than the effect, in metres, at seven spots of it. 0: level
//
// A particle that has to wait is born with an age below 0: it is not drawn, and the block's curves begin when its time has come.
//
//   user0.x  what it is (below) + 32 x how soon it gets simpler (Near, Far) + 256 if it carries the look: such a one is drawn at every distance, a small thing only near by
//            + 512 on a swing: a whip, slow at first and fastest at its end, and most of what flies up flies up there
//
//   what it is                      user0.y                user0.z                user0.w                  user1.x               user1.y            user1.z            user1.w
//    0 as the block says            -                      waits from             waits to (a sign: shares of it) -              seconds            gravity            drag
//    1 drawn in over the ground     from so far            to so far              radians round it         rises                 seconds            -                  -
//    2 a pebble that dances         within                 how high               turns a second           -                     seconds            -                  -
//    3 a crack in the ground        so far from the middle 0 dark, 1 glows        stays after the blow     pieces round it       seconds            -                  -
//    5 on a ring                    radius                 radians a second       0 ember, 1 flame         how many              seconds            -                  -
//    6 her shadow                   how many               -                      -                        -                     seconds            -                  -
//    7 jets of earth                how many jets          fastest                pieces of a jet          lowest, degrees       highest            gravity            drag
//    9 a ring that runs outwards    from                   to                     metres a second          0 dust 1 earth 2 glow how many           -                  -
//   10 what that ring leaves        from                   to                     metres a second          -                     -                  -                  -
//   11 along a swing                inner                  outer                  degrees                  from, degrees         seconds            how high           how many
//   12 thrown out of a swing        inner                  outer                  degrees                  from, degrees         seconds            metres a second    how many
//   13 a place that burns           0 flame 1 glow 2 burnt 3 ember 4 smoke, + 8 on a ring               radius   how many     how high           seconds            one round of it; glow: cools from that share of its time on
//   15 wind along the ground        from                   metres a second        drag                     how high              radians round it   reach              -
//   16 stays on its joint           metres to the camera   1: seams of cracks     -                        -                     seconds            -                  -
#include "kiln_hooks.hlsl"

static const float Pi = 3.14159265f;
static const float Near[4] = { 80.0f, 60.0f, 45.0f, 50.0f };      // from here on half of the small things are gone,
static const float Far[4] = { 170.0f, 130.0f, 90.0f, 100.0f };    // and from here on all of them, and every other of the rest

float4 mixes(uint seed)                 // four numbers out of one, 0 to 1
{
    uint4 h = seed + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}
float4 own(KilnSprite s) { return mixes(asuint(s.aux)); }          // as in embers.hlsl: four that stay the particle's own

uint what(KilnContext c) { return (uint)(c.user0.x + 0.5f) % 32u; }
uint soon(KilnContext c) { return ((uint)(c.user0.x + 0.5f) / 32u) % 4u; }
bool carries(KilnContext c) { return ((uint)(c.user0.x + 0.5f) / 256u) % 2u == 1u; }
bool whips(KilnContext c) { return c.user0.x > 511.5f; }
float seconds(KilnContext c, float otherwise) { return c.numbers0.x > 0.01f ? c.numbers0.x : otherwise; }

// Out from the middle, level: 0 is where the effect points, and on to its right.
float3 bearing(KilnContext c, float a)
{
    float3 z = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f));
    z.y = 0.0f;
    z = dot(z, z) > 0.0001f ? normalize(z) : float3(0.0f, 0.0f, 1.0f);
    return z * cos(a) + float3(z.z, 0.0f, -z.x) * sin(a);
}
float spot(KilnContext c, uint i)       // number1 to number7 as 0 to 6
{
    return i < 3u ? (i == 0u ? c.numbers0.y : i == 1u ? c.numbers0.z : c.numbers0.w) : (i == 3u ? c.numbers1.x : i == 4u ? c.numbers1.y : i == 5u ? c.numbers1.z : c.numbers1.w);
}
// How high the ground lies, of seven spots all round, at `far` of the way out to them.
float ground(KilnContext c, float a, float far)
{
    float x = frac(a / (2.0f * Pi) + 1.0f) * 7.0f;
    uint i = (uint)x % 7u;
    return lerp(spot(c, i), spot(c, (i + 1u) % 7u), frac(x)) * min(far, 1.2f);
}
// And of six spots along a swing.
float along(KilnContext c, float q, float far)
{
    float x = saturate(q) * 4.999f;
    uint i = (uint)x;
    return lerp(spot(c, i), spot(c, i + 1u), frac(x)) * min(far, 1.2f);
}
float3 at(KilnContext c, float a, float r, float y) { return c.origin + bearing(c, a) * r * c.scale + float3(0.0f, y * c.scale, 0.0f); }

// ---- her shadow: 17 spots of her shape, metres to her right and ahead of her middle, and how wide each is
static const float3 Shape[17] = {
    float3(0.0f, 0.0f, 4.4f), float3(0.0f, 2.4f, 3.8f), float3(0.0f, 4.7f, 2.4f), float3(0.0f, 6.6f, 2.2f), float3(0.0f, -2.6f, 3.2f), float3(0.0f, -5.0f, 2.0f), float3(0.0f, -7.2f, 1.4f),
    float3(2.6f, 1.6f, 4.0f), float3(-2.6f, 1.6f, 4.0f), float3(5.0f, 1.9f, 3.8f), float3(-5.0f, 1.9f, 3.8f), float3(7.4f, 0.8f, 3.2f), float3(-7.4f, 0.8f, 3.2f),
    float3(3.6f, -1.0f, 3.4f), float3(-3.6f, -1.0f, 3.4f), float3(6.0f, -1.2f, 2.8f), float3(-6.0f, -1.2f, 2.8f) };

// ---- where a piece is, `t` seconds after its time began
float3 jet(KilnContext c, float t)
{
    uint many = max((uint)c.user0.y, 1u), mine = c.index % many;
    float4 h = mixes(asuint(c.origin.x) * 31u + asuint(c.origin.z) * 17u + mine * 7919u);
    float link = ((float)(c.index / many) + 0.6f) / max(c.user0.w, 1.0f);           // 0 at its foot, 1 at its tip
    float a = 2.0f * Pi * ((float)mine + 0.7f * h.x) / (float)many, up = radians(lerp(c.user1.x, c.user1.y, h.y));
    float fast = c.user0.z * lerp(0.62f, 1.0f, h.z) * link, k = max(c.user1.w, 0.01f), e = (1.0f - exp(-k * t)) / k;
    float y = sin(up) * fast * e + c.user1.z * (t - e) / k;
    return at(c, a, 0.25f * (1.0f - link) + cos(up) * fast * e, y);
}
// Where on its way the piece lies, 0 to 1. Not one behind the other: however few of them a play shows ("count"), they lie over all of the way.
float spread(uint index, float r, float many) { return frac(0.618034f * (float)index + 0.8f * r / max(many, 1.0f)); }
float3 runs(KilnContext c, float4 r, float t)
{
    float ends = (c.user0.z - c.user0.y) / c.user0.w, over = max(t - ends, 0.0f), layer = c.user1.x;
    float a = 2.0f * Pi * spread(c.index, r.x, c.user1.y);
    float far = c.user0.y + c.user0.w * min(t, ends) + (1.0f - exp(-3.0f * over)) * c.user0.w * 0.2f - r.y * (layer < 0.5f ? 1.6f : 0.9f);
    float y = layer < 0.5f ? 0.45f + 0.5f * r.z : layer < 1.5f ? abs(sin(t * (7.0f + 5.0f * r.z) + r.w * 6.0f)) * (0.35f + 0.8f * r.w) * exp(-1.5f * over) : 0.25f;
    return at(c, a, far, y) + float3(0.0f, ground(c, a, far / c.user0.z), 0.0f);
}
// A swing: which share of its way it lies on, and which share of the time the wing or the tail needs to get there.
float place(KilnContext c, float4 r) { float p = spread(c.index, r.x, c.user1.w); return whips(c) ? pow(p, 0.6f) : p; }
float until(KilnContext c, float way) { return whips(c) ? pow(way, 0.625f) : way; }
float3 swings(KilnContext c, float4 r, float t, bool thrown)
{
    float lasts = seconds(c, c.user1.y), side = c.numbers1.w > 0.5f ? -1.0f : 1.0f;
    float lies_ = place(c, r), goes = until(c, lies_), q = t / lasts, hard = whips(c) ? 0.55f + 0.6f * lies_ : 1.0f;       // it leaves the wing when that is so far on its way
    float past = max(q - goes, 0.0f), far = (q < goes ? (whips(c) ? pow(max(q, 0.0f), 1.6f) : q) : lies_) + (1.0f - exp(-5.0f * past)) / 5.0f * (thrown ? 0.7f : 1.0f) * (whips(c) ? 0.6f : 1.0f);
    float a = side * radians(c.user1.x + c.user0.w * far), free = past * lasts, out_ = lerp(c.user0.y, c.user0.z, sqrt(r.y)), y;
    if (thrown) {
        float fast = c.user1.z * lerp(0.45f, 1.0f, r.z) * hard;
        out_ += fast * (1.0f - exp(-1.1f * free)) / 1.1f;
        y = 0.2f + fast * (0.25f + 0.5f * r.w) * free - 6.5f * free * free;
    } else {
        out_ += min(7.0f, 2.5f * c.user1.z) * (0.4f + r.z) * (1.0f - exp(-2.2f * free)) / 2.2f;
        y = min(0.4f, c.user1.z) + c.user1.z * hard * r.w * r.w * (1.0f - 0.3f * r.y) + 0.5f * (1.0f - exp(-free));
    }
    float lies = along(c, far, out_ / 10.0f);
    return at(c, a, out_, max(y, 0.05f)) + float3(0.0f, lies, 0.0f);
}
float3 drawn(KilnContext c, float4 r, float t, float life)
{
    float q = saturate(t / life), in_ = pow(q, 1.7f), far = lerp(c.user0.y * lerp(0.5f, 1.0f, r.y), c.user0.z * r.w, in_), a = 2.0f * Pi * r.z + c.user0.w * in_;
    return at(c, a, far, 0.12f + c.user1.x * r.x * in_ * in_) + float3(0.0f, ground(c, a, far / c.user0.y), 0.0f);
}
float3 blows(KilnContext c, float4 r, float t)
{
    float e = (1.0f - exp(-c.user0.w * t)) / c.user0.w, far = c.user0.y * (0.6f + 0.8f * r.x) + c.user0.z * (0.6f + 0.6f * r.y) * e, a = 2.0f * Pi * r.z + c.user1.y * e;
    return at(c, a, far, 0.15f + c.user1.x * r.w * r.w * (0.4f + 0.6f * saturate(t * 1.5f))) + float3(0.0f, ground(c, a, far / max(c.user1.z, 1.0f)), 0.0f);
}
// A place that burns: its pieces stay for all of it, and embers and smoke begin again and again.
float3 burning(KilnContext c, float4 r, float t, out float turn)
{
    bool ring = c.user0.y > 7.5f;
    uint layer = (uint)(c.user0.y + 0.5f) % 8u;
    float many = max(c.user0.w, 1.0f), i = (float)c.index;
    float a = ring ? 2.0f * Pi * (i + 0.6f * r.x) / many : i * 2.399963f + r.x * 0.9f, far = ring ? c.user0.z * (0.96f + 0.08f * r.y) : c.user0.z * sqrt((i + 0.35f + 0.4f * r.y) / many);
    turn = 0.0f;
    float y = 0.0f;
    if (layer >= 3u) {                  // each round of an ember or a puff of smoke begins somewhere else
        float x = t / c.user1.z + r.z;
        turn = frac(x);
        float4 h = mixes((uint)x * 97u + c.index * 7919u + asuint(c.origin.x));
        a += h.x * (ring ? 0.3f : 6.28f); far = ring ? far + h.y - 0.5f : c.user0.z * sqrt(h.y);
        y = c.user1.x * (layer == 3u ? turn : 0.15f + turn) * (0.5f + 0.7f * h.z);
        far += turn * (h.w - 0.3f) * 0.8f;
    } else y = layer == 0u ? c.user1.x * (0.94f + 0.22f * frac(7.0f * r.w)) : layer == 1u ? 0.3f : 0.08f;        // flames: neighbours don't end at one height
    float3 b = bearing(c, a) * far, n = kiln_rotate(c.rotation, float3(0.0f, 1.0f, 0.0f));             // on a slope, where the effect's own up leans, it burns along the slope
    return at(c, a, far, y) + float3(0.0f, ring ? ground(c, a, 1.0f) : n.y > 0.3f ? -dot(b.xz, n.xz) / n.y * c.scale : 0.0f, 0.0f);
}

float reaches(KilnContext c, float4 r) { return lerp(c.user0.y, c.user0.z, sqrt(r.x)); }                     // where on the ring's way it lies
float leaves(KilnContext c, float4 r, bool thrown)                                                          // seconds until the wing is there; dust is seen a little earlier, riding on it
{
    return max(until(c, place(c, r)) - (thrown ? 0.0f : 0.2f), 0.0f) * seconds(c, c.user1.y);
}
uint pattern(KilnContext c) { return (c.index + asuint(c.origin.x) / 7u + asuint(c.origin.z) / 5u) % 4u; }  // which of the four pictures of vfx/cracks.png

float4 cracked(KilnContext c) { return mixes(asuint(c.origin.x) * 13u + asuint(c.origin.z) * 29u + c.index * 7919u); }      // the glow lies in the same cracks as the dark

void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s);
    float4 r = own(s);
    uint kind = what(c);
    if (kind == 0u) s.age = -lerp(c.user0.z, c.user0.w, r.x) * (soon(c) == 1u ? seconds(c, c.user1.y) : 1.0f);
    else if (kind == 1u) { float all = seconds(c, c.user1.y); s.life = min(s.life, all); s.age = -(all - s.life) * saturate(1.7f * kiln_random(s)); }    // two of five are on their way all the time, the rest arrive with the blow
    else if (kind == 2u) { float all = seconds(c, c.user1.y); s.age = -all * 0.5f * r.x; s.life = all + s.age; }
    else if (kind == 3u) {
        // Its picture is the one its age says (the block has 0.001 pictures a second), so the age begins at a thousand for each.
        s.age = 1000.0f * (float)pattern(c);
        s.life = s.age + seconds(c, c.user1.y) + c.user0.w;
        r = cracked(c);
        s.roll = 6.2831853f * r.w;
        float a = 6.2831853f * ((float)c.index + 0.5f * r.x) / max(c.user1.x, 1.0f);
        s.position = c.origin + kiln_rotate(c.rotation, float3(sin(a), 0.0f, cos(a)) * c.user0.y * (0.75f + 0.5f * r.y) * c.scale);
        s.velocity = float3(0.0f, 0.0f, 0.0f);
    }
    else if (kind == 5u) s.life = seconds(c, c.user1.y) + 0.12f;
    else if (kind == 6u) s.life = seconds(c, c.user1.y) + 0.12f;
    else if (kind == 10u) s.age = -(reaches(c, r) - c.user0.y) / c.user0.w;
    else if (kind == 11u || kind == 12u) s.age = -leaves(c, r, kind == 12u);
    else if (kind == 13u) { s.age = r.z; s.life = r.z + seconds(c, c.user1.y) + 3.0f; }
    else if (kind == 16u && c.user0.z > 0.5f) { s.age = 1000.0f * floor(r.x * 3.999f); s.life = s.age + c.user1.y; s.roll = 6.2831853f * r.w; }    // its picture, as with the cracks in the ground
}

void flow(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    float4 r = own(s);
    if (soon(c) == 1u && c.numbers0.x < 0.0f) {         // the sign is broken off: what waits never comes, the rest fades where it is
        if (s.age < 0.0f) s.alive = false;
        s.life = min(s.life, s.age + 0.2f);
        return;
    }
    if (kind == 0u || kind == 10u) {                    // as the block says; but its pull and its drag begin with it, not while it waits
        if (s.age < 0.0f) { s.position -= s.velocity * c.dt; return; }
        if (kind == 10u && s.age < c.dt * 1.01f) {
            float a = 6.2831853f * r.y, far = reaches(c, r);
            s.position = at(c, a, far, 0.35f) + float3(0.0f, ground(c, a, far / c.user0.z), 0.0f);
            s.velocity += bearing(c, a) * c.user0.w * 0.22f * r.z;
        }
        s.velocity.y += c.user1.z * c.dt;
        s.velocity *= exp(-c.user1.w * c.dt);
        return;
    }
    float t = s.age, d = 0.01f;
    float3 now = s.position, before = now;
    if (kind == 1u) { now = drawn(c, r, t, s.life); before = drawn(c, r, t - d, s.life); }
    else if (kind == 2u) {
        float a = 6.2831853f * r.y, far = c.user0.y * sqrt(r.z), q = saturate(t / s.life);
        now = at(c, a, far, 0.06f + c.user0.z * q * q * (0.5f + 0.5f * r.w) * abs(sin(6.2831853f * c.user0.w * (0.8f + 0.4f * r.x) * t))) + float3(0.0f, ground(c, a, far / 6.0f), 0.0f);
        before = now;
    }
    else if (kind == 5u) {
        float all = seconds(c, c.user1.y), q = saturate(t / all), a = 6.2831853f * ((float)c.index + 0.7f * r.x) / max(c.user1.x, 1.0f) + c.user0.z * (t + 0.8f * t * q);
        float far = c.user0.y * (0.93f + 0.14f * r.y);
        now = at(c, a, far, c.user0.w > 0.5f ? 0.4f : 0.12f + 0.5f * r.z * (0.5f + 0.5f * sin(t * (3.0f + 4.0f * r.w) + r.x * 6.0f)));
        before = now - (at(c, a + c.user0.z * d, far, 0.0f) - at(c, a, far, 0.0f));
        now.y += ground(c, a, far / c.user0.y); before.y += now.y - before.y;
    }
    else if (kind == 6u) {
        float q = saturate(t / seconds(c, c.user1.y)), wide = lerp(0.3f, 1.0f, q * q);
        float3 of = Shape[c.index % 17u];
        float x = abs(of.x), left = of.x < 0.0f ? 1.0f : 0.0f;
        float up;
        if (x > 1.0f) { float mid = left > 0.5f ? spot(c, 1u) : spot(c, 2u), tip = left > 0.5f ? spot(c, 3u) : spot(c, 4u); up = x < 5.0f ? mid * x / 5.0f : lerp(mid, tip, saturate((x - 5.0f) / 3.0f)); }
        else if (of.y < 0.0f) up = of.y > -3.0f ? spot(c, 5u) * -of.y / 3.0f : lerp(spot(c, 5u), spot(c, 6u), saturate((-of.y - 3.0f) / 4.2f));
        else up = spot(c, 0u) * saturate(of.y / 6.6f);
        now = c.origin + kiln_rotate(c.rotation, float3(of.x, 0.0f, of.y) * wide * c.scale) + float3(0.0f, up * wide + 0.14f, 0.0f);
        before = now;
    }
    else if (kind == 7u) { now = jet(c, t); before = jet(c, t - d); now += (r.xyz - 0.5f) * (0.15f + 0.5f * t) * c.scale; }
    else if (kind == 9u) { now = runs(c, r, t); before = runs(c, r, t - d); }
    else if (kind == 11u || kind == 12u) { float all = t + leaves(c, r, kind == 12u); now = swings(c, r, all, kind == 12u); before = swings(c, r, all - d, kind == 12u); }
    else if (kind == 13u) { float turn; now = burning(c, r, t - r.z, turn); before = now; }
    else if (kind == 15u) { now = blows(c, r, t); before = blows(c, r, t - d); }
    else if (kind == 16u) {
        float3 to = c.cameraPosition - c.origin;
        now = c.origin + to / max(length(to), 0.01f) * c.user0.y * c.scale;
        if (c.user0.z > 0.5f) now += (r.yzw - 0.5f) * 0.9f * c.scale;
        before = now;
    }
    else return;
    s.position = now;
    s.velocity = kind == 3u ? float3(0.0f, 0.0f, 0.0f) : (now - before) / d;       // only for the way a piece is drawn along: its place doesn't come from it
}

// Dark, red, orange, nearly white.
float3 heat(float q) { return q < 0.5f ? lerp(float3(0.35f, 0.05f, 0.012f), float3(1.0f, 0.3f, 0.06f), q * 2.0f) : lerp(float3(1.0f, 0.3f, 0.06f), float3(1.5f, 0.85f, 0.32f), q * 2.0f - 1.0f); }

void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    float4 r = own(s);
    bool off = soon(c) == 1u && c.numbers0.x < 0.0f;
    if (s.age < 0.0f) { l.visible = false; return; }
    if (kind == 1u) l.scale.x *= 0.7f + 0.6f * r.w;
    else if (kind == 3u) {
        r = cracked(c);
        float all = seconds(c, c.user1.y), t = s.age - 1000.0f * (float)pattern(c), q = off ? 0.5f : saturate(t / all), over = off ? 0.0f : max(t - all, 0.0f), wait = c.index == 0u ? 0.0f : 0.25f * r.z;
        float opens = smoothstep(wait, 0.85f, q);
        l.scale *= lerp(0.3f, 1.0f, opens) * (0.85f + 0.3f * r.w);
        if (c.user0.z < 0.5f) l.alpha *= saturate(q * 3.0f - wait) * (1.0f - smoothstep(0.55f, 1.0f, over / max(c.user0.w, 0.01f)));
        else {
            float flare = over > 0.0f ? 1.2f * exp(-2.2f * over) : lerp(0.25f, 1.0f, q * q) * (0.9f + 0.1f * sin(t * (9.0f + 16.0f * q) + r.x * 6.0f));
            l.color *= heat(0.72f * (over > 0.0f ? exp(-1.2f * over) : q)) * flare;
            l.alpha *= saturate(q * 2.5f - wait) * saturate(flare * 3.0f);
        }
    }
    else if (kind == 5u) {
        float all = seconds(c, c.user1.y), q = off ? 0.6f : saturate(s.age / all);
        l.alpha *= smoothstep(0.35f * r.y, 0.35f * r.y + 0.25f, q);
        l.color *= heat(0.45f + 0.5f * q);
        if (c.user0.w > 0.5f) l.scale *= lerp(0.35f, 1.0f, q) * (0.75f + 0.5f * r.w);
        else l.scale *= (0.6f + 0.8f * r.z) * (0.8f + 0.35f * q);
    }
    else if (kind == 6u) {
        float q = off ? 0.5f : saturate(s.age / seconds(c, c.user1.y));
        float wide = Shape[c.index % 17u].z;
        l.scale *= wide * lerp(0.75f, 1.0f, q);         // the block's size is 1: far up she is small and her edge is soft
        l.alpha *= lerp(0.22f, 1.0f, q);
    }
    else if (kind == 7u) {
        float link = ((float)(c.index / max((uint)c.user0.y, 1u)) + 0.6f) / max(c.user0.w, 1.0f);
        l.scale *= lerp(1.25f, 0.6f, link) * (0.8f + 0.4f * r.w);
        l.alpha *= saturate(1.6f + (s.position.y - c.origin.y) / max(c.scale, 0.1f));
    }
    else if (kind == 9u) {
        float ends = (c.user0.z - c.user0.y) / c.user0.w, q = saturate(s.age / ends), left = 1.0f - saturate((s.age - ends) / max(s.life - ends, 0.01f));
        l.scale *= lerp(0.5f, 1.0f, q) * (0.75f + 0.5f * r.w);
        l.alpha *= saturate(s.age * 9.0f) * left;
        if (c.user1.x > 0.5f && c.user1.x < 1.5f) l.scale *= 0.3f + 0.7f * left;
        else l.scale.xy *= c.user1.x > 1.5f ? float2(1.7f, 0.6f) : float2(1.25f, 0.85f);        // wide and low: one band, not single balls
    }
    else if (kind == 11u || kind == 12u) l.scale *= (0.65f + 0.7f * r.w) * (whips(c) ? 0.7f + 0.5f * place(c, r) : 1.0f);
    else if (kind == 13u) {
        uint layer = (uint)(c.user0.y + 0.5f) % 8u;
        float all = seconds(c, c.user1.y), t = s.age - r.z, turn;
        burning(c, r, t, turn);
        if (layer == 0u) {
            float out_ = all * (0.72f + 0.3f * r.w), on = smoothstep(0.0f, 0.3f + 0.5f * r.y, t), off_ = 1.0f - smoothstep(out_ - 1.0f, out_, t);
            l.scale *= (0.7f + 0.6f * r.y) * (0.35f + 0.65f * on) * (0.45f + 0.55f * off_) * (1.0f + 0.08f * sin(t * (5.0f + 4.0f * r.x) + r.w * 6.0f));
            l.alpha *= on * off_;
        } else if (layer == 1u) {
            float from = c.user1.z, cold = saturate((t - all * from) / (all * (1.0f - from) + 2.0f));
            l.color *= lerp(float3(1.0f, 1.0f, 1.0f), float3(0.42f, 0.13f, 0.05f), cold) * (0.88f + 0.12f * sin(t * (2.0f + 3.0f * r.x) + r.w * 6.0f));
            l.alpha *= smoothstep(0.0f, 0.25f, t) * (1.0f - smoothstep(all, all + 2.6f, t));
            l.scale *= 0.8f + 0.4f * r.y;
        } else if (layer == 2u) l.alpha *= smoothstep(0.1f, 1.0f, t) * (1.0f - smoothstep(all + 1.4f, all + 3.0f, t));
        else {
            float ends = 1.0f - smoothstep(all - 0.5f, all + (layer == 3u ? 0.8f : 2.4f), t);
            l.alpha *= sin(Pi * pow(turn, 0.6f)) * ends * saturate(t * 2.0f);
            l.scale *= layer == 3u ? (0.6f + 0.8f * r.y) * (1.0f - 0.5f * turn) : lerp(0.45f, 1.4f, turn);
        }
    }
    else if (kind == 15u) { l.alpha *= c.numbers0.x > 0.001f ? saturate(c.numbers0.x) : 1.0f; l.scale.x *= 0.7f + 0.6f * r.w; }
    else if (kind == 16u) {
        float hard = c.numbers0.x > 0.001f ? saturate(c.numbers0.x) : 1.0f;
        l.alpha *= hard; l.scale *= 0.7f + 0.3f * hard;
        if (c.user0.z > 0.5f) {
            float lit = sin(Pi * saturate((s.age - 1000.0f * floor(r.x * 3.999f)) / c.user1.y));
            l.alpha *= lit; l.color *= heat(0.2f + 0.22f * lit); l.scale *= 0.8f + 0.4f * r.y;
        }
    }
    if (off) l.alpha *= saturate((s.life - s.age) * 5.0f);

    // Farther away there is less of it: first every other small thing goes, then all of them and every other of the rest, and those that stay are a little larger.
    float away = distance(c.cameraPosition, c.origin), near_ = Near[soon(c)], far_ = Far[soon(c)];
    float half_ = 1.0f - smoothstep(near_ * 0.9f, near_ * 1.1f, away), none = 1.0f - smoothstep(far_ * 0.9f, far_ * 1.1f, away);
    bool odd = (c.index & 1u) == 1u;
    if (!carries(c)) {
        l.alpha *= odd ? half_ : none;
        l.scale *= saturate(distance(c.cameraPosition, s.position) * 0.6f - 0.35f);          // nothing small flies into somebody's eye
    }
    else if (odd) l.alpha *= none;
    else l.scale *= 1.0f + 0.35f * (1.0f - none);
    if (l.alpha <= 0.004f) l.visible = false;
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
