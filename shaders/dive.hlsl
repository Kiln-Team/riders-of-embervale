// Her dive out of the sky, and the sign on the ground (blocks/dragon.vfx.json, "dragon-dive-fire" to "dragon-dive-edge"). She stays to be seen in it: a burning spear, no ball.
//
// The fire of her fall is moved with her by each player's own game, in every picture: it stands at her breast, and its forward points the way she falls (src/Dragon/Show/DiveFire.cs).
//   number0      how hot, 0 to 1: dark red, orange, nearly white at her nose. It comes from how fast she really is
//   number1      how fast she is, metres a second
//   number2..4   where her nose is, in metres before her breast: to the right, up, ahead. 0 ahead: where she is made to have it. She bends her neck back when she lands
// The flames on her neck and back (6) are told more of her neck, which looks down while she hangs there, and no speed:
//   number1, number6, number7   where the middle of her neck is, in metres before her breast: to the right, up, ahead
//   number5      0 while she hangs there and her flames rise, 1 when she has tipped over and they stream back along her
// The ember in her while she climbs (9) is told of her neck as the flames there are; number0 how much of it glows, 0 to 1.
// The embers on the front edge of a wing (8) run in two arcs, from her shoulder to the wrist and from there along the foremost finger. Each is played for itself, stands where its arc begins and is told, in metres from there:
//   number0 how much of it glows    number1 which arc: 0 left arm, 1 left hand, 2 right arm, 3 right hand    number2..4 a point of the edge about half way    number5..7 its end
// A wing's flames stand at her shoulder and are told where its bones are: number0 how hot, number1 as number5 above, number2..4 her elbow, number5..7 the joint of the
// foremost finger, both in metres from the shoulder.
// The sign stands on the ground, in the middle of the place:
//   number0      seconds until she strikes. Below 0: called off
//   number1..7   how much higher the ground lies than the effect, in metres, at seven spots round it, 13 m out. 0: level
//
//   user0.x  what it is               user0.y                  user0.z                user0.w               user1.x               user1.y              user1.z             user1.w
//    1 fire that streams along her    starts behind her nose   how far, cold          how far, hot          off her skin, share   waver, metres        seen from this heat how long, of its width
//    2 torn off her, stays behind     from behind her nose     to behind her nose     taken along, share    strewn, metres        how long, a second   seen from this heat -
//    3 the streak in the sky          behind her nose          strewn, metres         how many a second     dims, 1; smoke, 0     -                    seen from this heat -
//    4 the light at her nose          before her nose, metres  towards the camera     how large, hot        -                     -                    seen from this heat -
//    5 the red star of far away       of the distance          from here on, metres   all of it from here   towards the camera    -                    -                   -
//    6 licks up off her neck and back  from behind her nose    to behind her nose     rises, metres        aside, metres         longer the faster    seen from this heat streams, metres
//    7 the same off the bones of a wing  -                     -                      rises, metres        strewn, metres        longer the faster    seen from this heat streams, metres
//    8 embers on a wing's edge       how thick, metres      and for each metre off  how long, metres       strewn, metres        towards the camera   how many, share     -
//    9 the ember in her, climbing     where, breast to nose  towards the camera     how large             and for each metre off -                    -                   -
//   10 rises out of the ground        radius                   how high               one flight, seconds   falls again, 1        over the grass       earliest, share     -
//   11 light that lies on the grass   radius of its place      how high over it       beats, 1              earliest, share       -                    -                   -
//   12 the glow at the picture's edge how far out              how much               -                     -                     -                    -                   -
#include "kiln_hooks.hlsl"

static const float Tau = 6.2831853f;
static const float Nose = 6.9f, Tail = 16.0f;       // metres before her breast, and from her nose to the end of her tail (src: DragonNumbers.MadeAt)

float4 mixes(uint seed)                 // four numbers out of one, 0 to 1
{
    uint4 h = seed + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}
// What a piece keeps for life: which one it is, and behind the point how hot she was when it was born.
float4 own(KilnSprite s) { return mixes((uint)s.aux); }
float born(KilnSprite s) { return frac(s.aux); }
uint what(KilnContext c) { return (uint)(c.user0.x + 0.5f); }
float hot(KilnContext c) { return saturate(c.numbers0.x); }
float soft(float a, float b, float x) { x = saturate((x - a) / (b - a)); return x * x * (3.0f - 2.0f * x); }

// Dark red, red, orange, yellow, nearly white.
float3 heat(float q)
{
    q = saturate(q) * 4.0f;
    float3 a = float3(0.30f, 0.022f, 0.006f), b = float3(0.95f, 0.13f, 0.022f), d = float3(1.35f, 0.42f, 0.07f), e = float3(1.6f, 0.92f, 0.32f), f = float3(1.9f, 1.55f, 1.05f);
    return q < 1.0f ? lerp(a, b, q) : q < 2.0f ? lerp(b, d, q - 1.0f) : q < 3.0f ? lerp(d, e, q - 2.0f) : lerp(e, f, q - 3.0f);
}

// ---- her outline while she falls, by metres behind her nose: head and neck are thin, then come her shoulders and the shut wings, which lie back like an arrow's
float2 outline(float b)
{
    float wide = b < 3.0f ? lerp(0.30f, 0.62f, saturate(b / 3.0f)) : b < 6.4f ? lerp(0.62f, 2.3f, saturate((b - 3.0f) / 3.4f)) : lerp(2.3f, 4.7f, saturate((b - 6.4f) / 8.6f));
    float high = b < 3.0f ? lerp(0.30f, 0.60f, saturate(b / 3.0f)) : b < 7.0f ? lerp(0.60f, 1.25f, soft(3.0f, 7.0f, b)) : lerp(1.25f, 0.55f, saturate((b - 7.0f) / 8.0f));
    return float2(wide, high);
}
float back(float b) { return -0.15f + 0.75f * soft(4.0f, 15.0f, b); }            // her wings lie over her back: so much higher is the middle there
float3 bend(KilnContext c, float b) { float k = saturate(1.0f - b / 7.0f); return c.numbers1.x > 0.5f ? float3(c.numbers0.z, c.numbers0.w, c.numbers1.x - Nose) * k * sqrt(k) : 0.0f; }          // so far her neck is out of the line there
float3 along(KilnContext c, float a, float b, float off)
{
    float2 o = outline(b);
    return float3(cos(a) * (o.x + off), back(b) + sin(a) * (o.y + off), Nose - b);
}
float3 world(KilnContext c, float3 p) { return c.origin + kiln_rotate(c.rotation, p) * c.scale; }

// ---- a piece that streams along her: it starts at her nose or her shoulders, grows faster, and behind her tail nothing holds it any more
float went(KilnContext c, float4 r, float t) { return (c.user0.y + 0.9f * r.z + lerp(c.user0.z, c.user0.w, hot(c)) * (0.65f + 0.7f * r.w) * t * (0.45f + 0.55f * t)); }
float3 streams(KilnContext c, KilnSprite s, float t)
{
    float4 r = own(s);
    float b = went(c, r, t), a = Tau * r.x, free_ = saturate((b - Tail) / 12.0f);
    float wave = c.user1.y * (0.35f + 0.65f * t);
    float3 n = float3(kiln_noise(float3(b * 0.35f, r.x * 40.0f, s.age * 2.0f)), kiln_noise(float3(b * 0.35f + 31.0f, r.x * 40.0f, s.age * 2.0f)), 0.0f);
    float3 p = along(c, a, min(b, Tail - 1.0f), c.user1.x * (0.35f + 0.9f * r.y));
    p.z = Nose - b;
    p.xy = lerp(p.xy, p.xy * (0.55f + 0.5f * r.y), free_) + n.xy * wave * (1.0f + 1.4f * free_);
    p += bend(c, max(b, 0.0f));
    return p;
}

// ---- what licks off her at the top: small flames in tufts, some high and some hardly there. It goes with her; while she hangs it rises, and as she tips over it streams back along her
static const float Tufts = 11.0f, GapsTo = -0.34f;
float tuft(KilnContext c, float4 r) { return mixes((uint)(r.x * Tufts) * 131u + (what(c) == 7u ? 17u : 5u)).x; }         // how much of a flame stands there, 0 to 1
// An arc from here through one point to its end: so far along it, 0 to 1, and which way it goes there.
float3 arc(float3 mid, float3 end, float v, out float3 goes)
{
    float a = length(mid), m = clamp(a / max(a + length(end - mid), 0.01f), 0.2f, 0.8f);
    float3 to = (mid - m * m * end) / (2.0f * m * (1.0f - m));
    goes = 2.0f * (1.0f - v) * to + 2.0f * v * (end - to); goes /= max(length(goes), 0.001f);
    return 2.0f * v * (1.0f - v) * to + v * v * end;
}
// Her neck, from her breast to her nose.
float3 neck(KilnContext c, float v) { float3 goes; return arc(float3(c.numbers0.y, c.numbers1.zw), float3(c.numbers0.zw, c.numbers1.x), v, goes); }
// The embers on the front edge of a wing. So far from her shoulder, 0 to 1; how much glows there: most at the shoulder and nothing at the end, and always the same gaps, so that it is no line.
float outward(KilnContext c, KilnSprite s) { return 0.5f * (fmod(c.numbers0.y + 0.01f, 2.0f) >= 1.0f ? 1.0f + own(s).x : own(s).x); }
float smoulder(KilnContext c, float w)
{
    float side = c.numbers0.y > 1.5f ? 19.5f : 53.5f, n = 0.65f * kiln_noise(float3(w * 13.0f, side, 0.5f)) + 0.35f * kiln_noise(float3(w * 34.0f, side, 9.5f));
    return soft(GapsTo, GapsTo + 0.85f, n) * saturate(1.0f - w) * (0.9f + 0.4f * soft(0.55f, 0.05f, w)) * soft(0.0f, 0.05f, w);
}
float3 embers(KilnContext c, KilnSprite s, out float3 goes)
{
    float4 r = own(s); float3 p = world(c, arc(float3(c.numbers0.zw, c.numbers1.x), c.numbers1.yzw, r.x, goes) + (float3(r.y, r.z, frac(r.y * 37.0f)) - 0.5f) * c.user1.x), to = c.cameraPosition - p;
    goes = kiln_rotate(c.rotation, goes);
    return p + to / max(length(to), 0.01f) * c.user1.y * c.scale;          // out of her skin, or it hides them
}
float3 licks(KilnContext c, KilnSprite s, float t)
{
    float4 r = own(s); bool wing = what(c) == 7u;
    float u = (floor(r.x * Tufts) + 0.5f + 0.75f * (frac(r.x * Tufts) - 0.5f)) / Tufts, back_ = wing ? c.numbers0.y : c.numbers1.y;
    float3 p;
    if (wing) {
        float3 elbow = float3(c.numbers0.z, c.numbers0.w, c.numbers1.x), far = c.numbers1.yzw; float a = length(elbow), b = length(far - elbow), d = u * (a + b);
        p = (d < a ? elbow * (d / max(a, 0.01f)) : lerp(elbow, far, (d - a) / max(b, 0.01f))) + (float3(r.y, r.z, frac(r.y * 37.0f)) - 0.5f) * c.user1.x;
    }
    else {
        float b = lerp(c.user0.y, c.user0.z, u);
        p = float3((r.y - 0.5f) * 2.0f * (c.user1.x + 0.5f * outline(min(b, 6.0f)).x), 0.5f * outline(b).y, min(Nose - b, 0.0f));
        if (b < Nose) p += neck(c, 1.0f - b / Nose);
    }
    float3 goes = normalize(lerp(float3(0.0f, 1.0f, 0.0f), kiln_rotate(c.rotation, float3(0.0f, 0.10f, -1.0f)), saturate(back_)));
    float sway = 0.22f * t * kiln_noise(float3(r.x * 60.0f, r.y * 9.0f, s.age * 4.0f));
    return world(c, p) + (goes * lerp(c.user0.w, c.user1.w, saturate(back_)) * (0.45f + 0.8f * tuft(c, r)) * t * (0.6f + 0.4f * t) + float3(sway, 0.0f, -sway)) * c.scale;
}

// ---- the ground of the sign
float spot(KilnContext c, uint i) { return i < 3u ? (i == 0u ? c.numbers0.y : i == 1u ? c.numbers0.z : c.numbers0.w) : (i == 3u ? c.numbers1.x : i == 4u ? c.numbers1.y : i == 5u ? c.numbers1.z : c.numbers1.w); }
float3 ground(KilnContext c, float a, float far, float up)
{
    float x = frac(a / Tau + 2.0f) * 7.0f; uint i = (uint)x % 7u;
    return c.origin + float3(sin(a) * far, up, cos(a) * far) * c.scale + float3(0.0f, lerp(spot(c, i), spot(c, (i + 1u) % 7u), frac(x)) * min(far / 13.0f, 1.2f), 0.0f);
}
float whole(KilnContext c) { return c.numbers0.x > 0.01f ? c.numbers0.x : 3.4f; }

void begin(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    s.aux = floor(kiln_random(s) * 8191.0f) + min(hot(c), 0.99f);
    float4 r = own(s);
    if (kind == 2u || kind == 3u) {
        // Born somewhere along the way she has come since the last step: the trail has no gaps, however fast she is.
        float fast = c.numbers0.y;
        float b = kind == 2u ? lerp(c.user0.y, c.user0.z, r.x) : c.user0.y;
        float2 o = kind == 2u ? outline(min(b, Tail)) * sqrt(r.y) : float2(0.0f, 0.0f);
        float a = Tau * r.z, far = kind == 2u ? c.user1.x : c.user0.z;
        float3 p = float3(cos(a) * (o.x + far * r.w), back(b) + sin(a) * (o.y + far * r.w), Nose - b);
        float3 way = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f));
        s.position = world(c, p) - way * fast * c.dt * frac(r.x * 57.0f);
        s.velocity = kind == 2u ? way * fast * c.user0.w * (0.5f + r.y) + kiln_rotate(c.rotation, float3(cos(a), sin(a), 0.0f)) * (1.0f + 3.0f * r.w) * c.scale : way * max(fast, 0.5f) * 0.02f;
    }
    else if (kind == 1u) { s.position = world(c, streams(c, s, 0.0f)); s.velocity = -kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f)); }
    else if (kind == 6u || kind == 7u) { s.position = licks(c, s, 0.0f); s.velocity = (licks(c, s, 0.05f) - s.position) / (0.05f * max(s.life, 0.1f)); }
    else if (kind == 8u) { float3 goes; s.position = embers(c, s, goes); s.velocity = goes; }
    else if (kind == 9u) { s.position = world(c, neck(c, c.user0.y)); s.velocity = 0.0f; }
    else if (kind == 10u) { s.life = whole(c); }
    else if (kind == 11u || kind == 12u) s.life = whole(c) + 0.25f;
}

void flow(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    float4 r = own(s);
    float3 way = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f));
    if (kind == 1u) {
        float3 now = streams(c, s, c.t), next = streams(c, s, c.t + 0.02f);
        s.position = world(c, now); s.velocity = kiln_rotate(c.rotation, normalize(next - now)) * c.scale;
    }
    else if (kind == 6u || kind == 7u) { s.position = licks(c, s, c.t); s.velocity = (licks(c, s, c.t + 0.05f) - s.position) / (0.05f * max(s.life, 0.1f)); }
    else if (kind == 2u) s.velocity *= exp(-1.6f * c.dt);
    else if (kind == 3u) { float n = 0.5f * s.age; s.position += float3(kiln_noise(float3(s.position.y * 0.11f, n, 3.0f)), 0.0f, kiln_noise(float3(s.position.y * 0.11f, n, 19.0f))) * 0.35f * c.dt; }
    else if (kind == 4u || kind == 5u) {
        // The light at her nose goes with her head, on the line from her breast to her nose: as she lifts it to land, the way she falls no longer leads through it.
        float3 tip = c.numbers1.x > 0.5f ? float3(c.numbers0.zw, c.numbers1.x) : float3(0.0f, 0.0f, Nose), in_ = kind == 4u ? tip * (1.0f + c.user0.y / max(length(tip), 1.0f)) : float3(0.0f, 0.0f, Nose - 3.0f) + bend(c, 3.0f);
        float3 p = world(c, in_), to = c.cameraPosition - p;
        s.position = p + to / max(length(to), 0.01f) * (kind == 4u ? c.user0.z : c.user1.x) * c.scale; s.velocity = 0.0f;
    }
    else if (kind == 8u) { float3 goes; s.position = embers(c, s, goes); s.velocity = goes; }
    else if (kind == 9u) {
        float3 p = world(c, neck(c, c.user0.y)), to = c.cameraPosition - p;
        s.position = p + to / max(length(to), 0.01f) * c.user0.z * c.scale; s.velocity = 0.0f;
    }
    else if (kind >= 10u && c.numbers0.x < 0.0f) { s.life = min(s.life, s.age + 0.35f); s.velocity *= 0.9f; }
    else if (kind == 10u) {
        float x = s.age / c.user0.w + r.w, turn = frac(x); float4 h = mixes((uint)x * 97u + (uint)s.aux * 7919u);
        float a = Tau * h.x + 0.5f * turn * (h.w - 0.5f), up = c.user1.x > 0.5f ? 4.0f * turn * (1.0f - turn) : turn;
        float3 was = s.position;
        s.position = ground(c, a, c.user0.y * sqrt(h.y), c.user1.y + c.user0.z * (0.35f + 0.65f * h.z) * up * (0.45f + 0.55f * saturate(s.age / whole(c))));
        s.position += float3(sin(turn * 7.0f + 6.0f * h.w), 0.0f, cos(turn * 5.0f + 6.0f * h.z)) * 0.3f * turn;
        s.velocity = float3(0.0f, 1.0f, 0.0f);
    }
    else if (kind == 11u) { s.position = ground(c, Tau * r.x, 0.0f, c.user0.z); s.velocity = 0.0f; }
    else if (kind == 12u) {
        // Where the place lies, seen from here. When it is out of the picture, its light stands at that edge.
        float3 f = normalize(c.cameraForward), up = normalize(c.cameraUp), right = cross(up, f), to = c.origin + float3(0.0f, 2.0f, 0.0f) - c.cameraPosition;
        float2 d = float2(dot(to, right), dot(to, up)); float z = dot(to, f);
        if (z < 0.0f) d.y = -0.35f * length(d);                                     // behind one: down there, on its own side
        d /= max(length(d), 0.001f);
        float2 e = d / max(max(abs(d.x) / 1.12f, abs(d.y) / 0.66f), 0.001f);         // the edge of the picture, one metre before the eye
        s.position = c.cameraPosition + (f + right * e.x * c.user0.y + up * e.y * c.user0.y) * 1.2f; s.velocity = 0.0f;
    }
}

void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    float4 r = own(s);
    float t = c.t, q = hot(c);
    if (kind == 1u) {
        float b = went(c, r, t);
        l.alpha *= soft(c.user1.z - 0.12f, c.user1.z + 0.25f, q);
        l.color *= heat(q * (1.18f - 0.024f * min(max(b, 0.0f), 16.0f)) - 0.11f * r.y + 0.02f);     // at the end nearly white at her nose, yellow over her wings
        l.scale.x *= 0.65f + 0.7f * r.z;
        l.scale.y = l.scale.x * c.user1.w * (0.45f + 0.9f * q);
    }
    else if (kind == 2u) {
        l.alpha *= soft(c.user1.z - 0.1f, c.user1.z + 0.25f, born(s));
        l.color *= heat(0.04f + 0.90f * born(s) - (0.08f + 0.42f * born(s)) * t + 0.08f * r.y);     // as hot as she was where it left her
        l.scale *= 0.7f + 0.6f * r.z;
        if (c.user1.y > 0.0f) l.scale.y = l.scale.x + c.user1.y * length(s.velocity);
    }
    else if (kind == 6u || kind == 7u) {
        float much = tuft(c, r);
        l.alpha *= soft(c.user1.z, c.user1.z + 0.4f, born(s)) * step(frac(r.z * 13.0f), (0.25f + born(s)) * (0.25f + 0.9f * much));
        l.color *= heat(0.12f + 0.40f * born(s) + 0.10f * much - 0.24f * t + 0.08f * r.y);
        l.scale *= (0.55f + 0.5f * r.z) * (0.5f + 0.8f * much) * (kind == 7u ? 1.1f - 0.5f * r.x : 1.0f);          // smaller towards the tip of the wing
        if (c.user1.y > 0.0f) l.scale.y = l.scale.x + c.user1.y * length(s.velocity);
    }
    else if (kind == 3u) {
        float h = born(s);
        l.alpha *= soft(c.user1.z - 0.1f, c.user1.z + 0.3f, h);
        if (c.user1.x > 0.5f) { l.color *= heat(0.06f + 0.86f * h - 0.62f * sqrt(t)); l.alpha *= soft(14.0f, 55.0f, length(c.cameraPosition - s.position)) * soft(1.25f * t - 0.35f, 1.25f * t, 0.5f + 0.5f * kiln_noise(float3(s.position.y * 0.55f, floor(r.x * 3.0f) * 7.0f, 0.0f))); }      // over one's head it would be a rod; and it breaks up as it goes, or it would be a wire
        l.scale.y = max(length(s.velocity) * 50.0f / max(c.user0.w, 1.0f) * 3.0f, l.scale.x * 1.5f);          // three of them over one another: one line
    }
    else if (kind == 4u) { l.alpha *= soft(c.user1.z, 1.0f, q); l.color *= heat(0.35f + 0.6f * q); l.scale *= lerp(0.35f, c.user0.w, q); }
    else if (kind == 8u) {
        // Each glows up and goes out by itself: over one another that flickers slowly. Far away as thick as the eye needs to find it.
        float far = length(c.cameraPosition - s.position), away = soft(25.0f, 90.0f, far), w = outward(c, s), much = smoulder(c, w), wide = clamp(c.user0.z * far, c.user0.y, 0.7f) * (0.55f + 0.8f * r.z * r.z) * (0.55f + 0.45f * min(much, 1.0f)) * lerp(0.95f, 0.65f, w) * lerp(1.0f, 1.65f, away);
        l.alpha *= q * much * (0.35f + 0.65f * r.w) * step(frac(r.w * 13.0f), c.user1.z * (0.35f + 0.65f * much)); l.color *= heat(0.08f + 0.10f * q + 0.24f * much * r.w) * lerp(1.0f, 4.0f, away);
        l.scale = float3(wide, max(c.user0.w * (0.35f + r.y), wide * (1.0f + 1.7f * r.y * r.y)), 1.0f);
    }
    else if (kind == 9u) {
        float far = length(c.cameraPosition - s.position), breathes = 0.5f + 0.5f * sin(s.age * 2.1f + 6.0f * r.y);
        l.alpha *= q * (0.7f + 0.3f * breathes); l.color *= heat(0.16f + 0.16f * q + 0.05f * breathes); l.scale = max(c.user0.w, c.user1.x * far) * (0.9f + 0.2f * r.z);
    }
    else if (kind == 5u) {
        float far = length(c.cameraPosition - c.origin);
        l.scale = max(c.user0.y * far, 1.0f) * (0.7f + 0.5f * q) * (0.94f + 0.06f * sin(s.age * 31.0f)); l.alpha *= soft(c.user0.z, c.user0.w, far); l.color *= heat(0.10f + 0.80f * q);
    }
    else {
        float all = whole(c), u = saturate(s.age / all);
        float ends = c.numbers0.x < 0.0f ? saturate((s.life - s.age) / 0.35f) : 1.0f;
        if (kind == 10u) {
            float x = s.age / c.user0.w + r.w, turn = frac(x);
            l.alpha *= ends * soft(0.0f, 0.12f, turn) * (1.0f - soft(0.6f, 1.0f, turn)) * step(c.user1.z, u) * step(frac(r.z * 13.0f), 0.35f + 0.75f * u);
            l.scale *= 0.6f + 0.8f * r.y;
        }
        else if (kind == 11u) {
            float beat = c.user0.w > 0.5f ? 0.82f + 0.18f * sin(Tau * (1.1f * s.age + 0.9f * s.age * u)) : 1.0f;
            l.alpha *= ends * soft(c.user1.x, c.user1.x + 0.10f, u) * (0.55f + 0.45f * u) * beat;
            l.color *= lerp(1.0f, 1.8f, u * u);
        }
        else if (kind == 12u) {
            float3 to = normalize(c.origin + float3(0.0f, 2.0f, 0.0f) - c.cameraPosition); float seen = dot(to, normalize(c.cameraForward));
            l.alpha *= ends * c.user0.z * (1.0f - soft(0.62f, 0.80f, seen)) * soft(0.0f, 0.06f, u) * (0.7f + 0.3f * sin(Tau * 2.0f * s.age));
        }
    }
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
