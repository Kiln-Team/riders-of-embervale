// Her storm, the wind (blocks/dragon.vfx.json): she draws the air in ("dragon-storm-drawn"), each beat of her wings sends a front out over the ground ("dragon-storm-gust"), and between them it blows on ("dragon-storm-wind").
// The ring of fire it presses everybody into is in storm.hlsl.
//   number0      a gust: how hard, 0 to 1 (0: as hard as it can; below 0: she was struck down, and so much of it is left)     the wind: how hard it blows just now, 0 to 1     the draught: seconds until she beats
//   number1..7, user0, user1.x: storm_places.hlsli
//
//   what a piece is     a gust:      16 the line of dust at its front, 20 what is torn off it        17 streaks behind it        18 grass and leaves        19 embers
//                       the wind:    24 streaks round the camera             25 grass and leaves round it        26 streaks that tear past the player's own view (number0: how hard it pushes them)
//                       the draught: 28 grass and leaves                     29 streaks                  30 embers                  31 dust
#include "kiln_hooks.hlsl"
#include "storm_places.hlsli"

// ---- a gust: a front that runs out over the ground. How hard: number0
float hard(KilnContext c) { return c.numbers0.x > 0.001f ? saturate(c.numbers0.x) : 1.0f; }
float front(float t) { return Fast * t; }
// The front is one closed line all round her, everywhere as high: low, dense and dark at the ground, where it pushes, and torn only on top. 16: that line, piece beside piece. 20: what is torn off its crest and stays behind.
float crest(KilnContext c, float f) { return lerp(1.25f, 2.05f, saturate(f / 5.0f)) * lerp(1.0f, 0.8f, saturate((f - 10.0f) / 9.0f)) * (0.65f + 0.35f * hard(c)); }        // metres, to its top
float lasts_(KilnContext c, float t) { float f = front(t); return smoothstep(0.8f, 2.4f, f) * (1.0f - smoothstep(Stands - 1.5f, Stands + 2.5f, f)) * (0.55f + 0.45f * hard(c)); }
// It ducks where it is about to pass the eye: one sees her and the ring over it.
float ducks(KilnContext c, float a, float f) { return lerp(0.5f, 1.0f, smoothstep(2.0f, 9.0f, distance(at(c, a, f, 0.0f).xz, c.cameraPosition.xz))); }
Piece line_(KilnContext c, float t)
{
    Piece p;
    Place k = place(c, 4.0f);
    float4 r = its(c, k, 1u);
    float f = front(t), high = crest(c, f) * ducks(c, k.a, f) * (0.95f + 0.10f * r.x) * 1.25f, all = many(c) * (1.0f - c.user1.x), gap = Tau * f / max(all, 1.0f), row = (float)(k.seed & 1u);
    p.way = way(k.a); p.at = at(c, k.a, max(f - 0.5f - 0.7f * row, 0.3f), high * 0.47f);
    p.size = float2(k.near_ ? lerp(3.6f, 4.6f, r.y) : clamp(3.2f * gap, 3.0f, 9.5f), high); p.turn = 0.0f; p.heat = lerp(0.86f, 1.02f, row) * (0.95f + 0.10f * r.z);
    p.alpha = lasts_(c, t) * k.seen; p.round = frac(r.w + 0.9f * t);
    return p;
}
Piece dust(KilnContext c, float t)
{
    Piece p;
    Place k = place(c, 4.0f);
    float4 r = its(c, k, 1u);
    float f = front(t), high = crest(c, f) * ducks(c, k.a, f), back = r.x * r.x * 3.4f, wide = 0.42f * high;
    float turned = Tau * r.y + f / 1.2f;
    p.way = way(k.a); p.at = at(c, k.a, max(f - 0.6f - back, 0.3f), high * (0.80f + 0.42f * r.z * r.z) * (1.0f - 0.07f * back) + 0.12f * wide * cos(turned));
    p.turn = turned; p.heat = 1.02f + 0.16f * r.w;
    float s = (0.55f + 1.35f * wide) * (0.7f + 0.6f * r.w) * (1.0f + 0.14f * back); p.size = float2(s * (k.near_ ? 1.2f : 1.7f), s);
    p.alpha = lasts_(c, t) * k.seen * (0.72f - 0.17f * back); p.round = 0.15f + 0.6f * frac(r.w + 0.3f * t);
    return p;
}
Piece streaks(KilnContext c, float t)
{
    Piece p;
    Place k = place(c, 4.0f);
    float4 r = its(c, k, 1u);
    float f = front(t) - 0.3f - 7.0f * r.y * r.y, a = k.a + 0.05f * sin(f * 0.35f + 6.0f * r.x);
    p.way = way(a); p.at = at(c, a, max(f, 0.5f), 0.25f + 2.6f * r.z * r.z);
    p.turn = 0.0f; p.heat = 0.0f; p.size = float2(0.6f + 0.9f * r.w, 0.7f + 0.8f * r.x); p.round = 0.0f;
    p.alpha = smoothstep(1.0f, 3.0f, f) * (1.0f - smoothstep(Stands - 2.0f, Stands + 3.0f, f)) * (0.35f + 0.65f * hard(c)) * k.seen;
    return p;
}
// Grass that the front tears out where it comes over it, and embers that it takes along: thrown up, carried with it, left behind.
Piece torn(KilnContext c, float t, bool ember)
{
    Piece p;
    Place k = place(c, 5.0f);
    float4 r = its(c, k, 1u), h = its(c, k, 2u);
    float3 cam = camera(c);
    float from = k.near_ ? clamp(cam.y - 7.0f + 13.0f * r.x, 2.0f, Stands + 1.0f) : lerp(2.0f, Stands + 1.0f, sqrt(r.x));
    float since = t - from / Fast - 0.06f * r.w, u = max(since, 0.0f), lasts = ember ? 0.9f + 0.7f * h.x : 1.0f + 0.8f * h.x, s = (0.6f + 0.4f * hard(c));
    float drag = ember ? 0.9f : 1.0f, run = Fast * lerp(0.6f, 1.08f, r.y) * s * (1.0f - exp(-drag * u)) / drag, up = 0.15f + (1.4f + 3.4f * r.z) * s * u - (ember ? 1.2f : 2.6f) * u * u + 0.22f * sin(u * (7.0f + 5.0f * h.y) + 6.0f * h.z);
    float a = k.a + 0.10f * (h.w - 0.5f) * u;
    p.way = way(a); p.at = at(c, a, from + run, max(up, 0.06f));
    p.turn = Tau * h.z + (h.w - 0.5f) * 14.0f * u; p.heat = ember ? 0.95f - 0.45f * saturate(u / lasts) : 0.0f;
    float size = ember ? 0.7f + 0.7f * h.y : 0.6f + 0.9f * h.y * h.y; p.size = float2(size, size);
    p.alpha = since < 0.0f ? 0.0f : saturate(u * 14.0f) * (1.0f - smoothstep(lasts * 0.65f, lasts, u)) * k.seen; p.round = r.w;
    return p;
}

// ---- the draught: everything runs in to her along the ground, faster and faster, and up under her
Piece drawn(KilnContext c, float t, uint kind)
{
    Piece p;
    Place k = place(c, 4.0f);
    float all = c.numbers0.x > 0.05f ? c.numbers0.x : 2.8f, lasts, x, q;
    float4 r = its(c, k, 1u);
    lasts = lerp(0.9f, 1.5f, r.x); x = t / lasts + r.y; q = frac(x);
    float4 h = its(c, k, 2u + (uint)x);
    float3 cam = camera(c);
    float from = k.near_ ? cam.y + 9.0f * h.x : kind == 30u ? lerp(12.0f, 34.0f, h.x) : lerp(7.0f, 26.0f, sqrt(h.x)), to = k.near_ ? max(cam.y - 9.0f - 4.0f * h.y, 1.2f) : 1.0f + 0.35f * from * h.y;
    float far = lerp(from, to, lerp(0.55f * q, 1.0f, q * q) * q);
    float a = k.a + 0.12f * (h.z - 0.5f) + 0.5f * q * exp(-far / 7.0f);
    float under = 1.0f - smoothstep(1.5f, 7.0f, far), y = (kind == 31u ? 0.45f : 0.12f + 0.5f * h.w * h.w) + under * under * 3.2f * h.w + (kind == 28u ? 0.25f * abs(sin(9.0f * q + 6.0f * h.y)) : 0.0f) + (kind == 29u ? 1.1f * h.z * h.z : 0.0f);
    p.way = -way(a); p.at = at(c, a, far, y);
    p.turn = Tau * h.z + (h.w - 0.5f) * 11.0f * q; p.heat = 0.9f - 0.3f * q;
    float size = kind == 31u ? (1.1f + 1.3f * h.y) * (0.7f + 0.6f * q) : 0.6f + 0.9f * h.y * h.y; p.size = float2(size * (kind == 31u ? 2.1f : 1.0f), size); if (kind == 31u) p.turn = 0.25f * (h.z - 0.5f);
    p.alpha = saturate(t * 1.6f - 0.4f * r.z) * (1.0f - smoothstep(all - 0.15f, all + 0.35f, t)) * saturate(q * 6.0f) * (1.0f - smoothstep(0.8f, 1.0f, q)) * k.seen; p.round = kind == 31u ? 0.15f + 0.5f * q : r.w;
    return p;
}

Piece piece(KilnContext c, float t)
{
    uint kind = what(c);
    if (kind == 16u) return line_(c, t);
    if (kind == 20u) return dust(c, t);
    if (kind == 17u) return streaks(c, t);
    if (kind == 18u || kind == 19u) return torn(c, t, kind == 19u);
    return drawn(c, t, kind);
}

float3 box(uint kind) { return kind == 26u ? float3(9.0f, 4.4f, 9.0f) : float3(17.0f, 4.5f, 17.0f); }       // the wind is made only round the camera: what leaves this box comes in again on its other side
bool blows(uint kind) { return kind >= 24u && kind <= 26u; }

void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = 0.0f; s.age = 0.0f; s.life = 1000.0f; s.spin = 0.0f;
    s.velocity = float3(0.0f, 0.0f, 0.0f);
    uint kind = what(c);
    if (blows(kind)) { float4 r = own(c, 0u); s.position = c.cameraPosition + (r.xyz - 0.5f) * box(kind); }
}
void drifts(inout KilnSprite s, KilnContext c)               // 24, 25, 26
{
    float4 r = own(c, 0u);
    float hard_ = saturate(c.numbers0.x);
    uint kind = what(c);
    float3 rel = s.position - c.cameraPosition, wide = box(kind);
    rel -= wide * floor(rel / wide + 0.5f);
    s.position = c.cameraPosition + rel;
    float3 out_ = s.position - c.origin; float y = out_.y; out_.y = 0.0f; float far = length(out_); out_ /= max(far, 0.01f);
    float lies_ = ground(c, atan2(out_.x, out_.z), far);
    float3 wind = out_ * (kind == 26u ? 24.0f : 3.5f + 13.0f * hard_) * (0.75f + 0.5f * r.w) + float3(0.0f, (kind == 25u ? 1.6f : 0.5f) * sin(s.aux * (2.0f + 3.0f * r.y) + 6.0f * r.z), 0.0f) + kiln_curl(s.position * 0.25f, 0.0f) * 1.4f;
    if (y < lies_ + 0.25f) { wind.y = 1.4f; s.position.y = max(s.position.y, c.origin.y + lies_ + 0.1f); }
    s.velocity += (wind - s.velocity) * (1.0f - exp(-4.0f * c.dt));
}
void flow(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    s.aux += c.dt; s.life = 1000.0f;
    float t = s.aux;
    if (kind < 24u && front(t) > Ends + (kind == 18u || kind == 19u ? 14.0f : 0.0f)) { s.alive = false; return; }
    if (blows(kind)) { drifts(s, c); s.age = t; }
    else {
        Piece p = piece(c, t);
        s.velocity = float3(0.0f, 0.0f, 0.0f);
        if (kind == 17u || kind == 19u || kind == 29u || kind == 30u) {                       // drawn along their way: from where it was at the last tick
            float3 v = (p.at - s.position) / max(c.dt, 0.002f) + s.velocity; float fast = length(v);                 // the game has moved it on by its velocity already
            s.velocity = fast > 30.0f || t < c.dt * 1.5f ? p.way * 12.0f : v;
        }
        s.position = p.at;
        s.age = 1000.0f * clamp(p.round, 0.0f, 0.98f);
    }
    if (kind == 18u || kind == 25u || kind == 28u) {                                      // torn.png: a row for what it is, four pictures as it turns over
        float4 r = own(c, 7u);
        float row = r.x < 0.42f ? 0.0f : r.x < 0.66f ? 1.0f : r.x < 0.93f ? 2.0f : 3.0f;
        s.age = 1000.0f * (row * 4.0f + floor(frac(t * (0.8f + 1.6f * r.y) + r.z) * 4.0f) + 0.5f) / 16.0f;
    }
}
void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    float t = s.aux, eye = distance(s.position, c.cameraPosition);
    if (kind == 26u) {
        // Only at the edges of the picture: what it looks at stays clear.
        float3 to = s.position - c.cameraPosition; float ahead = dot(to, c.cameraForward), aside = length(to - c.cameraForward * ahead); float3 rel = abs(to) / (box(kind) * 0.5f);
        float hard_ = saturate(c.numbers0.x);
        l.alpha *= smoothstep(0.42f, 0.80f, aside / max(ahead, 0.4f)) * smoothstep(0.9f, 1.5f, aside) * saturate((1.0f - max(rel.x, rel.z)) * 4.0f) * hard_ * step(own(c, 0u).w, 0.25f + 0.85f * hard_);
        l.scale.x *= c.user0.w * saturate(eye / 3.0f);
    }
    else if (blows(kind)) {
        float4 r = own(c, 0u);
        float hard_ = saturate(c.numbers0.x); float3 rel = abs(s.position - c.cameraPosition) / (box(kind) * 0.5f); float2 out_ = s.position.xz - c.origin.xz; float far = length(out_);
        l.alpha *= saturate((1.0f - max(rel.x, rel.z)) * 4.0f) * smoothstep(2.5f, 5.5f, far) * (1.0f - smoothstep(Stands - 1.5f, Stands + 0.5f, far)) * step(r.w, 0.35f + 0.75f * hard_) * (kind == 24u ? 0.35f + 0.65f * hard_ : 1.0f) * smoothstep(1.2f, 3.0f, eye);
        l.scale *= c.user0.w * (0.6f + 0.8f * r.x); if (kind == 24u) l.scale.x *= saturate(eye / 7.0f);
        if (kind == 25u) l.roll = Tau * r.y + t * (r.z - 0.5f) * 14.0f;
    }
    else {
        Piece p = piece(c, t);
        l.scale.xy *= p.size * c.user0.w; l.alpha *= p.alpha;
        if (kind == 19u || kind == 30u) l.color *= heat(p.heat) * c.user0.z; else if (kind == 16u || kind == 20u) l.color *= p.heat;
        if (kind == 20u) l.roll = p.turn * 0.25f * (dot(p.way, cross(c.cameraUp, c.cameraForward)) < 0.0f ? -1.0f : 1.0f);
        else if (kind == 18u || kind == 28u || kind == 31u) l.roll = p.turn;                                                    // the others lie along their way, which the game has worked out already
        if (kind == 17u || kind == 29u) l.scale.x *= saturate(eye / 7.0f);                                                       // a streak right before the eye isn't a white bar
        if (kind == 16u) { float close = smoothstep(2.5f, 11.0f, eye); l.alpha *= lerp(0.12f, 1.0f, close); }                    // the line is thinner right before the eye, but never cut out
        else l.alpha *= kind == 20u ? smoothstep(5.0f, 14.0f, eye) : kind == 31u ? smoothstep(1.2f, 5.0f, eye) : smoothstep(1.2f, 3.2f, eye);
        if (c.user1.z > 0.5f) l.color *= c.user0.z * lerp(0.35f, 1.0f, saturate(length(s.position.xz - c.origin.xz) / Stands));
    }
    if (kind < 24u && c.numbers0.x < 0.0f) l.alpha *= saturate(-c.numbers0.x);
    thins(l, c);
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
