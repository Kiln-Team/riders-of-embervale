// The last act of the fight: the sky burns, and meteors fall out of it (blocks/dragon.vfx.json, "dragon-red-sky" to "dragon-meteor-sign"; the code: src/Dragon/Show/RedSky.cs).
//
// The sky is no weather and touches nothing of the server's: it is a shell of clouds that hangs far out round each player's own camera, behind everything that stands near; its depthFade is so long that
// what stands a little farther out than the shell still shows through it.
// The game does not sort see-through pieces: it averages all that lie over a pixel, near or far, and what is large on the screen it lays over all that is small, whatever is nearer. So in the grown sky every direction has ONE piece that
// covers, all others there are thin or show the same; and no piece of the sky is ever large: the ball round it (0.71 of its largest side) stays under 7.5 degrees, a quarter of the picture's width at most. What
// has to be larger is hung there in four quarters. What the code tells it,
// in every picture; when the seconds stand still for a while nobody holds it any more, and it is gone:
//   number0        how much of it has grown, 0 to 1, evenly in time. Nothing of it travels: first a dull red lies over the sky, then veils of cloud show here and there and thicken, each place at a time of its own,
//                  and last their burning edges and the hole light up. It goes the same way back
//   number1        seconds since it began
//   number2, 3     where the meteors come from, on the map, 1 m long (x and z of the way back)
//   number4        how much of its flashing one sees, 0 to 1
//   number5        how light it is outside, 0 at night to 1 at noon: the brighter the day, the harder it has to burn
//   number6        how much lighter it is straight above, 0 to 1: while she falls out of there
// A meteor and its sign:
//   number0        seconds until it strikes. Below 0: called off; one in the air by those seconds, its sign by any
//   number1..3     how fast it flies, metres a second in the world's axes; it flies straight, and the effect stands where it starts
//
//   user0.x  what it is             user0.y              user0.z              user0.w               user1.x             user1.y              user1.z             user1.w
//    1 a tile of the sky            how many             metres away          its width at 240 m           what 255 stands for -                    -                   -
//    2 a bank that drifts by        how many quarters    metres away          its width             -                   -                    -                   -
//    3 the dull red it begins with  -                    metres away          its width             -                   -                    -                   -
//    9 the sky while it thickens    -                    metres away          its width             what 255 stands for -                    -                   -
//    8 a veil it begins with        how many quarters    metres away          its width             -                   -                    -                   -
//    5 ash, 6 an ember              how wide a box       how high             falls, m/s            drifts, m/s         sways, metres        -                   -
//   10 a light at the rock (one that is ahead of it: 1.75 times as bright)
//                                    ahead of it, metres  at least, of 1 m far -                     -                   -                    -                   -
//   11 fire that streams off it     how many             how long             how wide              one round, seconds  widens               frames of picture   -
//   12 its streak                   how many             how long             how wide              narrows to, share   -                    -                   -
//   13 left on its way              how many             lives, seconds       strewn, metres        rises, m/s          taken along, share   frames of picture   comes out from here on
//   16 the flash where it strikes  how wide             lives, seconds       -                     -                   -                    -                   -
//   17 what flies up there         how many             how far out          how wide              lives, seconds      up, metres           frames of picture   -
//   15 fire that stays on its way: as 13, but it burns out narrower instead of wider
//   14 it breaks through            grows to             lives, seconds       -                     -                   -                    -                   -
//   20 on the ground of the sign    0 burnt 1 dark crack 2 glowing crack 3 glow      its width             strewn, metres      how many             from this share on  heat, 0 to 1
//   21 a flame at its torn edge     how many             radius               how wide              pictures in a fire  -                    -                   -
//   23 fire shoots from a crack how many             strewn, metres       how high, metres     one burst, seconds  frames of picture    -                   -
//   22 it rises there               radius below         how high             one flight, seconds   radius above        0 spark 1 crumb 2 hot air                -
#include "kiln_hooks.hlsl"

static const float Tau = 6.2831853f, Golden = 2.39996323f;

float4 mixes(uint seed)                 // four numbers out of one, 0 to 1
{
    uint4 h = seed + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}
uint what(KilnContext c) { return (uint)(c.user0.x + 0.5f); }
bool four(KilnContext c) { uint k = what(c); return k == 2u || k == 8u; }                             // one cloud, four pieces
uint which(KilnContext c) { return four(c) ? c.index / 4u : c.index; }
float4 own(KilnContext c) { return mixes(which(c) * 7919u + what(c) * 104729u); }                    // the sky is the same one each time
float4 mine(KilnContext c) { return mixes(c.index * 7919u + what(c) * 104729u + asuint(c.origin.x) * 13u + asuint(c.origin.z) * 29u); }      // no two meteors are
float soft(float a, float b, float x) { x = saturate((x - a) / (b - a)); return x * x * (3.0f - 2.0f * x); }
float grown(KilnContext c) { return saturate(c.numbers0.x); }
// When it comes here, 0 (first) to 1 (last): neighbours come at nearly the same time, so that the sky grows in patches as wide as three or four clouds.
float later(float3 way) { return soft(-0.45f, 0.45f, kiln_noise(way * 1.05f + float3(5.3f, 1.7f, 8.9f))); }
// How thick it is here by now: that is the soft-edged tiles' (kind 9), of which there is as much where two meet as elsewhere, but which are not so clear, and don't cover all where they meet. The sharp ones, whose edges
// lie over each other, come when the same picture is behind them everywhere: then nobody sees where one ends.
// The six over one's head look the same way and would come as one large piece, before or after those round them: up there it comes evenly.
float thick(KilnContext c, float3 way) { return soft(0.0f, 1.0f, (grown(c) - 0.14f - 0.24f * lerp(later(way), 0.5f, soft(0.78f, 0.96f, way.y))) / 0.36f); }
float sharp(KilnContext c) { return soft(0.64f, 0.84f, grown(c)); }
// How far its glow has come: the edges of the clouds first, the hole last.
float glows(KilnContext c, float3 way) { float d = later(way.zxy); return soft(0.60f + 0.12f * d, 0.86f + 0.14f * d, grown(c)); }
float hot(KilnContext c) { return soft(0.78f, 1.0f, grown(c)); }
float3 hole(KilnContext c)              // the way to where they come from, 46 degrees up
{
    float2 h = c.numbers0.zw; float n = length(h); h = n > 0.01f ? h / n : float2(0.0f, 1.0f);
    return float3(h.x * 0.695f, 0.719f, h.y * 0.695f);
}
// What a colour of the sky, as it shall look, has to be here. The colours over the whole picture (RedSky.Dusk) let one see the ground and lift the dark clouds with it, so all of the sky is painted with more contrast:
// its pictures by art/dragon/red_dome.py and red_cloud.py (CONTRAST), and what they are multiplied with here. By day those colours take more away. Measured on a fight in the game.
float3 painted(KilnContext c, float3 looks) { float day = saturate(c.numbers1.y); return (1.18f + 0.36f * day) * (1.0f - 0.1f * soft(0.0f, 0.45f, day)) * pow(max(looks, 0.0f), 1.28f); }
// A slow unrest over the whole sky, 0 to 1.
float throbs(KilnContext c, float3 way) { return soft(-0.55f, 0.75f, kiln_noise(way * 1.7f + float3(3.7f, c.numbers0.y * 0.16f, 1.3f))); }
float flashes(KilnContext c, float3 way)        // now and then it lights up from within, somewhere, as wide as a cloud
{
    float t = c.numbers0.y * 0.45f, k = floor(t), f = t - k; float4 h = mixes((uint)k * 31u + 5u), g = mixes((uint)k * 57u + 11u); if (h.x < 0.45f) return 0.0f;
    float high = 0.15f + 0.55f * h.z, r = sqrt(1.0f - high * high), far = distance(way, float3(sin(Tau * h.y) * r, high, cos(Tau * h.y) * r));
    return exp(-pow(far / (0.38f + 0.20f * h.w), 2.0f)) * soft(0.02f, 0.30f, way.y) * exp(-7.0f * f) * saturate(f * 30.0f) * (0.6f + 0.4f * sin(f * (50.0f + 30.0f * g.x)));
}
float reach(float up) { return lerp(1.0f, 0.74f, soft(0.05f, 0.85f, up)); }       // it hangs lower over one's head than at the horizon
// The rows of art/dragon/red_dome.py, which paints the sky and prints these numbers: 9.47 degrees from row to row, two rows of plain vapour below the horizon for one who is high up, then 38 tiles round the
// horizon and fewer and fewer up to 14 round the top. Written out as sums, since a loop or a table does not come through the cook whole.
static const float Step = 9.4736842f;
float from(float x, float at) { return x >= at ? 1.0f : 0.0f; }
float row_of(float i) { return from(i, 38.0f) + from(i, 76.0f) + from(i, 114.0f) + from(i, 152.0f) + from(i, 190.0f) + from(i, 226.0f) + from(i, 258.0f) + from(i, 286.0f) + from(i, 310.0f) + from(i, 330.0f) + from(i, 344.0f); }
float first(float k) { return 38.0f * min(k, 5.0f) + 36.0f * from(k, 6.0f) + 32.0f * from(k, 7.0f) + 28.0f * from(k, 8.0f) + 24.0f * from(k, 9.0f) + 20.0f * from(k, 10.0f) + 14.0f * from(k, 11.0f); }
float many_in(float k) { return 38.0f - 2.0f * from(k, 5.0f) - 4.0f * (from(k, 6.0f) + from(k, 7.0f) + from(k, 8.0f) + from(k, 9.0f)) - 6.0f * (from(k, 10.0f) + from(k, 11.0f)); }
float reach_of(float k) { return -1.0f + 3.0f * from(k, 4.0f) + from(k, 5.0f) + from(k, 6.0f) - from(k, 8.0f) - 2.0f * (from(k, 10.0f) + from(k, 11.0f)); }        // how far to each side the tiles with the hole go; -1: none
float hole_at(float k) { return 138.0f + 5.0f * from(k, 5.0f) + 7.0f * (from(k, 6.0f) + from(k, 9.0f) + from(k, 10.0f)) + 9.0f * (from(k, 7.0f) + from(k, 8.0f)) + 3.0f * from(k, 11.0f); }
float tile(KilnContext c)               // which picture hangs there: the same ones twice round, but round the hole those with the hole
{
    float i = (float)c.index, k = row_of(i), many = many_in(k), n = i - first(k), half_ = 0.5f * many, side = n > half_ ? n - many : n, wide = reach_of(k);
    if (k < 2.0f) return 186.0f - k;
    if (abs(side) <= wide) return hole_at(k) + side + wide;
    return 0.5f * (first(k) - 76.0f) + (n >= half_ ? n - half_ : n);
}
float3 on_sphere(float a, float y) { float r = sqrt(saturate(1.0f - y * y)); return float3(sin(a) * r, y, cos(a) * r); }
float3 way_of(KilnContext c)
{
    uint kind = what(c); float4 r = own(c); float many = max(four(c) ? 0.25f * c.user0.y : c.user0.y, 1.0f), i = (float)which(c);
    if (kind == 1u || kind == 3u || kind == 9u) {      // the hole is painted at 0: the whole sky is turned until it looks where they come from
        float k = row_of(i);
        return on_sphere(Tau * (i - first(k)) / many_in(k) + atan2(c.numbers0.z, c.numbers0.w), sin(radians(Step * (k - 2.0f))));
    }
    if (kind == 8u) return on_sphere(i * Golden + 0.9f * (r.x - 0.5f) + c.numbers0.y * 0.004f * (r.y - 0.5f), clamp(lerp(0.0f, 0.95f, (i + 0.5f) / many) + 0.16f * (r.z - 0.5f), -0.02f, 0.97f));
    return on_sphere(i * Golden + c.numbers0.y * 0.004f * (0.6f + 0.8f * r.y), lerp(0.10f, 0.92f, (i + 0.5f) / many) + 0.05f * (r.z - 0.5f));
}
// How wide and how high a whole bank or veil is; a veil breathes a little as it grows.
float2 cloud(KilnContext c, float3 w)
{
    float4 r = own(c); float up = saturate(w.y), begins = 0.07f + 0.42f * frac(r.x * 7.0f);
    float wide = c.user0.w * (what(c) == 2u ? 0.75f + 0.45f * r.x : (0.80f + 0.20f * r.z) * (0.94f + 0.06f * soft(begins, begins + 0.5f, grown(c))));
    wide = min(wide, 0.365f * c.user0.z * reach(w.y));       // a quarter of it stays small on the screen over one's head, too, where it hangs nearer
    return what(c) == 2u ? float2(wide, wide * lerp(0.62f, 1.0f, soft(0.04f, 0.5f, up))) : float2(wide, wide * lerp(0.36f, 0.80f, soft(0.04f, 0.7f, up)) * (0.75f + 0.5f * r.w));
}
// From its middle to that of its quarter, as the cook turns a piece that stands across its way ("align": "across").
float3 quarter(KilnContext c, float3 w, float roll)
{
    float2 n = float2((float)(c.index & 1u) - 0.5f, 0.5f - (float)((c.index >> 1) & 1u)) * 0.5f * cloud(c, w); float3 top = normalize(float3(0.0f, 1.0f, 0.0f) - w * w.y), o = cross(top, w) * n.x + top * n.y;
    return o * cos(roll) - cross(w, o) * sin(roll);
}

// ---- a meteor
float seconds(KilnContext c, float otherwise) { float n = c.numbers0.x < -1.01f ? -c.numbers0.x : c.numbers0.x; return n > 0.01f ? n : otherwise; }
// A sign that is called off goes out in a quarter of a second. Its age is taken: it says which piece of the picture is shown. So its life counts that, from 20,000 on: no age comes near it.
static const float Counts = 20000.0f;
float goes_out(KilnSprite s) { return s.life > 2.0f * Counts ? 0.0f : saturate((s.life - Counts) * 4.0f); }
float3 fast(KilnContext c) { return dot(c.numbers0.yzw, c.numbers0.yzw) > 1.0f ? c.numbers0.yzw : float3(0.0f, -60.0f, 0.0f); }
float born(KilnContext c, float4 r, float all) { return c.user1.w + (all - c.user1.w) * ((float)c.index + r.x) / max(c.user0.y, 1.0f); }
float round_(KilnSprite s, KilnContext c) { return s.aux / max(c.user1.x, 0.05f) + (float)c.index / max(c.user0.y, 1.0f); }

// How the ground breaks at this place: the same cracks for the dark and for what glows in them, and a torn edge all round, 0.72 to 1.04 of its radius.
float4 lies(KilnContext c, uint i) { return mixes(asuint(c.origin.x) * 13u + asuint(c.origin.z) * 29u + i * 7919u); }
float torn(KilnContext c, float a) { float3 p = float3(sin(a), cos(a), 0.37f * frac(c.origin.x)) ; return 0.88f + 0.16f * kiln_noise(p * 2.2f + c.origin * 0.7f) + 0.07f * kiln_noise(p * 6.0f + c.origin); }
float3 on(KilnContext c, float a, float far, float up) { return c.origin + kiln_rotate(c.rotation, float3(sin(a) * far, up, cos(a) * far)) * c.scale; }

void begin(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c); s.aux = kind <= 9u ? c.numbers0.y : 0.0f; s.age = 0.0f;
    if (kind == 1u || kind == 3u || kind == 9u) s.roll = 0.0f;
    if (kind == 2u) s.roll = 0.4f * (own(c).w - 0.5f);
    if (kind == 8u) s.roll = 0.7f * (own(c).w - 0.5f);
    if (kind == 5u || kind == 6u) s.roll = Tau * own(c).w;
    if (kind == 11u || kind == 13u || kind == 15u) s.roll = Tau * mine(c).w;
    if (kind == 20u) s.roll = Tau * (c.user0.y > 0.5f ? lies(c, c.index).w : mine(c).w);
    if (kind == 22u && c.user1.y > 0.5f) s.roll = c.user1.y < 1.5f ? Tau * mine(c).w : 0.0f;
    s.life = 1.0e6f;
}

void flow(inout KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    if (kind <= 9u) {
        // Held: it lives as long as somebody goes on telling it the time. Its age is which piece of the picture it shows; how long nobody has said anything is behind the thousands.
        float n = kind == 2u ? (float)(which(c) % 4u) : floor(3.99f * own(c).z), picture = kind == 1u || kind == 3u || kind == 9u ? tile(c) : four(c) ? 8.0f * floor(n * 0.5f) + 2.0f * (n % 2.0f) + (float)(c.index & 1u) + 4.0f * (float)((c.index >> 1) & 1u) : 0.0f, silent = c.numbers0.y != s.aux ? 0.0f : frac(s.age / 1000.0f) * 1000.0f - 100.0f;
        if (c.numbers0.y != s.aux || s.age < 1.0f) silent = 0.0f;
        s.aux = c.numbers0.y; s.age = 1000.0f * picture + 100.0f + silent;
        if (silent > 1.5f) { s.alive = false; return; }
        if (kind <= 4u || kind >= 7u) { float3 w = way_of(c); s.position = c.cameraPosition + w * c.user0.z * (kind == 1u || kind == 3u || kind == 9u ? 1.0f : reach(w.y)) + (four(c) ? quarter(c, w, s.roll) : (float3)0.0f); s.velocity = -w; return; }
        float4 r = own(c); float t = c.numbers0.y;
        float3 box = float3(c.user0.y, c.user0.z, c.user0.y), p = r.xyz * box + float3(c.user1.x * (0.7f + 0.6f * r.w), -c.user0.w * (0.6f + 0.8f * r.x), 0.35f * c.user1.x * (r.y - 0.2f)) * t;
        p += c.user1.y * float3(sin(t * (0.7f + r.x) + r.y * Tau), 0.4f * sin(t * (1.1f + r.y) + r.z * Tau), sin(t * (0.6f + r.z) + r.x * Tau));
        float3 q = (p - c.cameraPosition) / box; s.position = c.cameraPosition + (frac(q) - 0.5f) * box; s.velocity = 0.0f; s.roll += c.dt * (r.w - 0.5f) * 5.0f;
        return;
    }
    s.aux += c.dt;
    float t = s.aux, all = seconds(c, kind >= 20u ? 2.2f : 2.0f); float4 r = mine(c); bool off = c.numbers0.x < 0.0f;
    if (kind < 20u) {
        float3 v = fast(c), dir = normalize(v), side = normalize(cross(dir, float3(0.31f, 0.2f, 0.93f))), other = cross(dir, side);
        if (kind != 13u && kind != 15u && kind != 14u && kind != 16u && kind != 17u && (t >= all || off)) { s.alive = false; return; }
        if (kind == 10u) { s.position = c.origin + v * t + dir * c.user0.y; s.velocity = v; }
        else if (kind == 11u) {
            float n = round_(s, c), turn = frac(n); float4 h = mixes((uint)n * 97u + c.index * 7919u); float a = Tau * h.x, behind = c.user0.z * pow(turn, 1.25f);
            behind = min(behind, length(v) * t); s.position = c.origin + v * t - dir * (behind - 0.5f) + (side * cos(a) + other * sin(a)) * c.user0.w * sqrt(h.y) * (0.35f + 0.65f * turn);
            s.velocity = -v; s.age = turn * c.user1.z * 0.97f / 24.0f;
        }
        else if (kind == 12u) { float n = min(c.user0.z, length(v) * t); s.position = c.origin + v * t - dir * n * pow(((float)c.index + 0.5f) / max(c.user0.y, 1.0f), 1.25f); s.velocity = v; }
        else if (kind == 13u || kind == 15u) {
            float from = born(c, r, all), old = t - from, lives = c.user0.z * (0.7f + 0.6f * r.y);
            if (off && old < 0.0f || old > lives) { s.alive = false; return; }
            float3 at = c.origin + v * from; float e = (1.0f - exp(-3.0f * max(old, 0.0f))) / 3.0f;
            s.position = at + (mixes(c.index * 31u + 5u).xyz - 0.5f) * 2.0f * c.user0.w * (0.4f + 0.5f * max(old, 0.0f)) + v * c.user1.y * e + float3(0.0f, c.user1.x * max(old, 0.0f), 0.0f);
            s.velocity = v * 0.1f; if (kind == 15u) s.roll = 0.5f * (r.w - 0.5f); s.age = saturate(old / lives) * c.user1.z * 0.98f / 24.0f;
        }
        else if (kind == 16u || kind == 17u) {
            float old = t - all, lives = kind == 16u ? c.user0.z : c.user1.x * (0.7f + 0.6f * r.y); if (off || old > lives) { s.alive = false; return; }
            float e = 1.0f - exp(-3.5f * max(old, 0.0f)), a = Tau * r.x; s.velocity = float3(0.0f, 1.0f, 0.0f);
            s.position = c.origin + v * all + (kind == 16u ? float3(0.0f, 0.12f * c.user0.y, 0.0f) : float3(cos(a) * c.user0.z * sqrt(r.z) * e, 0.4f * c.user0.w + c.user1.y * (0.25f + 0.75f * r.w) * e, sin(a) * c.user0.z * sqrt(r.z) * e));
            if (kind == 17u) s.age = saturate(old / lives) * c.user1.z * 0.98f / 24.0f;
        }
        else { if (t > c.user0.z || off) { s.alive = false; return; } s.position = c.origin; s.velocity = 0.0f; }
        return;
    }
    if (off) { s.life = s.life > 2.0f * Counts ? Counts : s.life + c.dt; if (goes_out(s) >= 1.0f) { s.alive = false; return; } }
    else if (t > all + 0.35f) { s.alive = false; return; }
    if (kind == 20u) {
        uint layer = (uint)(c.user0.y + 0.5f); float4 h = layer == 0u ? r : lies(c, c.index);
        s.position = on(c, Tau * h.x, c.user0.w * sqrt(h.y), 0.05f + 0.04f * (float)layer + 0.004f * (float)c.index); s.velocity = 0.0f; s.age = 1000.0f * (layer == 1u || layer == 2u ? floor(h.z * 3.99f) : layer == 0u ? floor(12.0f + 3.99f * h.z) : 0.0f) + 1.0f;
    }
    else if (kind == 23u) {
        float x = t / (c.user1.x * (0.55f + 0.95f * r.w)) + 0.15f + 0.45f * r.z, turn = frac(x); float4 h = lies(c, 40u + c.index + 64u * (uint)x); float high = c.user0.w * (0.6f + 0.5f * h.w) * c.scale;      // all of them are out at once as it begins
        s.position = on(c, Tau * h.x, c.user0.z * sqrt(h.y), 0.0f) + float3(0.0f, high * lerp(0.30f, 0.62f, turn), 0.0f); s.velocity = float3(0.25f * (h.z - 0.5f), 1.0f, 0.0f); s.age = turn * c.user1.y * 0.98f / 24.0f;
    }
    else if (kind == 21u) {
        float a = Tau * ((float)c.index + 0.9f * r.x) / max(c.user0.y, 1.0f), wide = c.user0.w * (0.55f + 0.9f * r.w * r.w); s.position = on(c, a, torn(c, a) * c.user0.z - 0.5f * r.y, 0.0f) + float3(0.0f, 0.22f * wide * c.scale, 0.0f);
        s.velocity = float3(0.0f, 1.0f, 0.0f); s.age = (floor(r.z * 2.99f) * c.user1.x + frac(r.y + t * (0.8f + 0.5f * r.x) * 24.0f / c.user1.x) * (c.user1.x - 1.0f)) / 24.0f;
    }
    else {
        float x = t / (c.user0.w * (0.75f + 0.5f * r.w)) + r.z, turn = frac(x); float4 h = mixes((uint)x * 97u + c.index * 7919u); bool crumb = c.user1.y > 0.5f && c.user1.y < 1.5f;
        float up = crumb ? turn * turn : turn, wide = lerp(c.user0.y, c.user1.x, saturate(up * 1.6f)), a = Tau * h.x + 2.2f * up * (h.w - 0.3f);
        s.position = on(c, a, wide * sqrt(h.y), 0.08f) + float3(0.35f * sin(turn * 9.0f + h.z * 6.0f), c.user0.z * up * (0.35f + 0.65f * h.w), 0.35f * cos(turn * 7.0f + h.y * 6.0f)) * c.scale;
        s.velocity = float3(0.6f * cos(turn * 9.0f + h.z * 6.0f), c.user0.z / c.user0.w, 0.0f); if (crumb) s.age = t * (0.5f + r.x) + r.y; if (c.user1.y > 1.5f) s.age = frac(turn + r.x) * 15.0f / 24.0f;
    }
}

// Dark red, orange, yellow, nearly white.
float3 heat(float q) { return q < 0.5f ? lerp(float3(0.42f, 0.05f, 0.010f), float3(1.0f, 0.36f, 0.06f), q * 2.0f) : lerp(float3(1.0f, 0.36f, 0.06f), float3(1.35f, 1.0f, 0.52f), q * 2.0f - 1.0f); }

void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    uint kind = what(c);
    if (kind <= 9u) {
        float g = grown(c), hot_ = hot(c), silent = frac(s.age / 1000.0f) * 1000.0f - 100.0f, held = 1.0f - soft(0.3f, 1.4f, silent); float4 r = own(c);
        if (kind <= 4u || kind >= 7u) {
            float3 w = -s.velocity; float up = saturate(w.y), a = thick(c, w), glow = glows(c, w), behind = 1.0f - soft(0.86f, 0.98f, g);       // what the sky grew out of goes slowly once the clear one covers it: one sees through that
            // Where nothing but vapour is to be seen, along the horizon and in the hole, every tile has the same brightness: one would see their edges.
            float3 h = hole(c); float near = exp(-pow(acos(clamp(dot(w, h), -1.0f, 1.0f)) / 0.50f, 2.0f)), beat = lerp(0.72f, throbs(c, w), soft(0.08f, 0.34f, w.y) * (1.0f - saturate(near * 1.8f))), flash = kind <= 2u ? flashes(c, w) * c.numbers1.x * soft(0.96f, 1.0f, g) : 0.0f;
            float mouth = soft(0.22f, 0.70f, near); glow = lerp(glow, soft(0.66f, 0.95f, g), mouth);       // the hole lights up as one
            // Straight above nearly all of it is black smoke: she would fall before nothing. As light as it is lower down, and not where the hole burns.
            float above = c.numbers1.z * soft(0.55f, 0.85f, up) * (1.0f - mouth);
            if (kind == 1u || kind == 9u) {
                // By night the red along the horizon is all one sees her against, and the colours over the picture take more from it than from the clouds above: there it is painted brighter, the lower the more. None of it from dusk on.
                float night = 1.0f - soft(0.0f, 0.3f, saturate(c.numbers1.y)), low = 1.0f + 0.4f * night * exp(-up * up / 0.084f);
                l.color = low * (1.0f + 4.0f * above) * c.user1.x * painted(c, ((0.62f + 0.75f * beat * beat) * lerp(0.26f, 1.15f, glow) * lerp(1.0f, 0.22f + 0.78f * hot_, mouth) + 1.1f * flash * float3(1.0f, 0.8f, 0.6f)) / 1.16f);
                l.scale = c.user0.w * c.user0.z / 240.0f; l.alpha = (kind == 1u ? sharp(c) : (1.0f - pow(saturate(1.0f - a), 1.0f / 3.0f)) * behind) * held;       // it hangs there three times
            }
            else if (kind == 3u) {
                float day = saturate(c.numbers1.y); l.color = 0.12f * painted(c, (1.0f + 2.0f * day) / (1.0f + 0.7f * day) / 1.55f); l.scale = c.user0.w * c.user0.z / 240.0f; l.alpha = soft(0.0f, 0.50f, g) * behind * held;
            }
            else if (kind == 8u) {      // it shows, thickens and is taken up by the sky behind it; it breathes a little as it does, and hardly moves
                float begins = 0.07f + 0.42f * frac(r.x * 7.0f); l.scale = float3(0.5f * cloud(c, w), 1.0f);
                l.color = painted(c, (0.06f + 0.12f * r.w) * lerp(0.6f, 1.7f, soft(0.45f, 0.85f, g)) * lerp(float3(1.0f, 0.42f, 0.34f), float3(1.0f, 0.70f, 0.60f), r.y)); l.alpha = 0.78f * soft(begins, begins + 0.38f, g) * (1.0f - soft(0.70f, 0.99f, g)) * soft(-0.10f, 0.06f, w.y) * (1.0f - 0.7f * soft(0.3f, 0.9f, near)) * held;
            }
            else {      // a bank of cloud in front of it
                l.scale = float3(0.5f * cloud(c, w), 1.0f);
                l.color = painted(c, (lerp(0.95f, 0.38f, soft(0.04f, 0.60f, up)) * (0.10f + 0.90f * beat * beat) * lerp(0.25f, 1.2f, glow) + 0.8f * near * hot_) * lerp(float3(1.0f, 0.62f, 0.50f), float3(1.0f, 1.0f, 0.95f), saturate(near * 1.3f)) + 2.4f * flash * float3(1.0f, 0.7f, 0.5f));
                l.color *= 1.0f + 1.6f * above; l.alpha = 0.75f * soft(0.42f + 0.2f * r.w, 0.80f + 0.2f * r.w, g) * held * (1.0f - soft(0.25f, 0.8f, near));
            }
        }
        else {
            float3 q = abs(s.position - c.cameraPosition) / float3(c.user0.y, c.user0.z, c.user0.y) * 2.0f; float away = distance(s.position, c.cameraPosition), rim = max(q.x, max(q.y, q.z));
            l.scale *= (0.6f + 0.8f * r.x) * saturate(away * 0.7f - 0.6f); l.alpha *= (1.0f - soft(0.75f, 1.0f, rim)) * soft(0.30f, 0.95f, g) * held;
            if (kind == 5u) l.scale.y *= 0.35f + 0.65f * abs(sin(c.numbers0.y * (1.0f + 1.6f * r.y) + r.z * Tau)); else l.color *= (0.35f + 0.65f * pow(abs(sin(c.numbers0.y * (1.5f + 2.5f * r.y) + r.z * Tau)), 2.0f)) * (0.7f + 0.5f * hot_);
        }
        if (l.alpha <= 0.004f) l.visible = false;
        return;
    }
    float t = s.aux, all = seconds(c, kind >= 20u ? 2.2f : 2.0f), away = distance(c.cameraPosition, s.position); float4 r = mine(c); bool off = c.numbers0.x < 0.0f;
    if (kind == 10u) { l.color *= c.user0.y > 0.1f ? 1.75f : 1.0f; l.scale = max(l.scale.x * (0.94f + 0.06f * sin(t * 41.0f)), away * c.user0.z); l.alpha *= saturate(t * 6.0f); }
    else if (kind == 11u) { float turn = frac(round_(s, c)); l.scale *= lerp(1.0f, c.user1.y, soft(0.0f, 0.35f, turn)) * (1.0f - 0.72f * soft(0.35f, 1.0f, turn)) * (0.75f + 0.5f * r.y); l.scale = max(l.scale, away * 0.011f * (1.0f - turn)); l.alpha *= saturate(turn * 9.0f) * (1.0f - soft(0.55f, 1.0f, turn)); l.color *= lerp(1.6f, 0.55f, turn); }
    else if (kind == 12u) {              // seen from the side the pieces reach into each other, seen from the front they are round
        float x = ((float)c.index + 0.5f) / max(c.user0.y, 1.0f), n = min(c.user0.z, length(fast(c)) * t), wide = max(c.user0.w, away * 0.012f) * lerp(1.0f, c.user1.x, x), across = length(cross(normalize(fast(c)), (c.cameraPosition - s.position) / max(away, 0.01f)));
        l.scale = float3(wide, max(wide, 3.4f * n / max(c.user0.y, 1.0f) * pow(x, 0.25f) * across), 1.0f); l.alpha *= saturate(t * 5.0f) * pow(1.0f - x, 0.8f);
    }
    else if (kind == 13u || kind == 15u) {
        float old = t - born(c, r, all), x = old / (c.user0.z * (0.7f + 0.6f * r.y)); if (x < 0.0f) { l.visible = false; return; }
        l.scale *= (kind == 13u ? lerp(0.55f, 1.35f, pow(x, 0.6f)) : lerp(1.25f, 0.30f, pow(x, 0.7f))) * (0.7f + 0.6f * r.z); if (kind == 15u) l.scale.y *= 1.9f; l.alpha *= saturate(x * 14.0f) * (1.0f - soft(0.35f, 1.0f, x)); if (off) l.alpha *= 0.5f;
    }
    else if (kind == 16u || kind == 17u) {
        float old = t - all, x = saturate(old / (kind == 16u ? c.user0.z : c.user1.x * (0.7f + 0.6f * r.y))); if (old < 0.0f) { l.visible = false; return; }
        if (kind == 16u) { l.scale = c.user0.y * lerp(0.45f, 1.0f, pow(x, 0.35f)) * float3(1.0f, 0.55f, 1.0f); l.alpha *= pow(1.0f - x, 2.2f); }
        else { l.scale = c.user0.w * lerp(0.45f, 1.3f, pow(x, 0.5f)) * (0.75f + 0.5f * r.z); l.alpha *= saturate(x * 16.0f) * (1.0f - soft(0.45f, 1.0f, x)); }
    }
    else if (kind == 14u) { float x = t / c.user0.z; l.scale = lerp(0.5f, 1.0f, pow(x, 0.4f)) * c.user0.y; l.alpha *= pow(1.0f - x, 1.6f) * saturate(t * 30.0f); }
    else {
        float q = saturate(t / all), over = off ? goes_out(s) : saturate((t - all) * 3.0f);
        if (kind == 20u) {
            uint layer = (uint)(c.user0.y + 0.5f); float far = distance(s.position, c.origin) / max(5.0f * c.scale, 0.1f), from = max(c.user1.y, 0.75f * far * (layer == 0u ? 0.5f : 1.0f)), come = soft(from - 0.12f, from + 0.10f, q);      // it breaks open from the middle outwards
            l.scale = c.user0.z * lerp(0.55f, 1.0f, come) * (0.8f + 0.4f * r.y) * c.scale; l.alpha *= come * (1.0f - over);
            if (layer >= 2u) l.color *= heat(c.user1.z * lerp(1.0f, 0.55f, saturate(far)) * lerp(0.70f, 1.0f, q)) * (0.80f + 0.20f * sin(t * (7.0f + 9.0f * r.x) + r.z * Tau) + 0.18f * sin(t * 23.0f * (0.6f + r.w)));
        }
        else if (kind == 23u) {     // from the first moment, hardest then and again before it strikes: whoever stands in the middle of it in high grass and looks ahead sees nothing of the ground
            float x = t / (c.user1.x * (0.55f + 0.95f * r.w)) + 0.15f + 0.45f * r.z, turn = frac(x), high = c.user0.w * (0.6f + 0.5f * lies(c, 40u + c.index + 64u * (uint)x).w), now = 1.0f - 0.35f * soft(0.4f, 1.0f, t) + 0.35f * soft(0.6f, 1.0f, q);
            l.scale = float3(l.scale.x * (0.7f + 0.6f * r.y) * lerp(1.0f, 0.7f, turn), high * lerp(0.75f, 1.0f, turn), 1.0f) * c.scale; l.color *= lerp(1.2f, 0.6f, turn);
            l.alpha *= saturate(t * 30.0f + 0.4f) * now * saturate(turn * 10.0f) * (1.0f - soft(0.55f, 1.0f, turn)) * saturate(away * 0.7f - 0.9f) * (1.0f - over);
        }
        else if (kind == 21u) { float come = soft(0.08f, 0.45f, q - 0.25f * r.x), wide = c.user0.w * (0.55f + 0.9f * r.w * r.w); l.scale = float3(wide, 0.55f * wide * (0.6f + 0.5f * q), 1.0f) * lerp(0.4f, 1.0f, come) * c.scale; l.alpha *= come * (1.0f - over); }
        else {
            float turn = frac(t / (c.user0.w * (0.75f + 0.5f * r.w)) + r.z), kind_ = c.user1.y; l.alpha *= (1.0f - over) * saturate(t * 6.0f);
            if (kind_ < 0.5f) { l.color *= 1.25f; l.scale *= (0.5f + 0.9f * r.y) * (1.0f - 0.5f * turn); l.scale.y *= 3.2f; l.alpha *= saturate(turn * 10.0f) * (1.0f - turn * turn) * (0.6f + 0.4f * sin(t * 31.0f * (0.5f + r.x) + r.y * Tau)); l.scale = max(l.scale, away * float3(0.0022f, 0.0060f, 0.0f)); }
            else if (kind_ < 1.5f) { l.scale *= 0.5f + 1.0f * r.y * r.y; l.alpha *= saturate(turn * 12.0f) * saturate((1.0f - turn) * 5.0f); }
            else { l.scale *= lerp(0.7f, 1.5f, turn) * (0.8f + 0.4f * r.y); l.scale.y *= 1.9f; l.alpha *= sin(3.14159f * turn) * (0.7f + 0.3f * sin(t * 17.0f * (0.6f + r.x) + r.z * Tau)); }
        }
    }
    if (l.alpha <= 0.004f) l.visible = false;
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
