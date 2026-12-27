// What the two shaders of her storm share (storm.hlsl, gust.hlsl): how the ground lies, and where a piece stands on a circle. Included, never built alone.
//   number1..7           how the ground lies at 14 bearings, two in each: (near a + 64 x far a) + 4096 x (near b + 64 x far b); near is 19 m from the middle, far 40 m; quarters of a metre, 32 is as high as the effect. 0: level
//   user0.x  what a piece is + 256 if it carries the look (from far away only those are drawn)
//   user0.y  how many of them     user0.z  how bright     user0.w  how large     user1.x  so many of them, out of all, are near the camera (0 to 1)
//   user1.y  0, or another number: a second layer of the same kind that stands in other places     user1.z  1: seen in the light of the ring of fire, the brighter the nearer to it
static const float Pi = 3.14159265f, Tau = 6.28318531f;
static const float Stands = 19.0f, Wide = 40.0f;            // where the ring comes to rest, and the farther of the two circles the ground is known on
static const float Fast = 14.0f, Ends = 32.0f;           // the front of a gust runs so many metres a second (FrontRuns in StormCourse.cs) and is gone there

float4 mixes(uint seed)                 // four numbers out of one, 0 to 1
{
    uint4 h = seed + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}
uint what(KilnContext c) { return (uint)(c.user0.x + 0.5f) % 64u; }
bool carries(KilnContext c) { return c.user0.x > 255.5f; }
float many(KilnContext c) { return max(c.user0.y, 1.0f); }
uint layer(KilnContext c) { return what(c) * 104729u + (uint)(c.user1.y + 0.5f) * 611953u; }
float4 own(KilnContext c, uint more) { return mixes(c.index * 7919u + layer(c) + asuint(c.origin.x) + asuint(c.origin.z) * 31u + more * 15485863u); }

// ---- the ground
float word(KilnContext c, uint i) { return i < 4u ? c.numbers0[i] : c.numbers1[i - 4u]; }
float2 lies(KilnContext c, uint i)
{
    uint w = (uint)(word(c, 1u + i / 2u) + 0.5f);
    if (w == 0u) return float2(0.0f, 0.0f);
    w = (i & 1u) == 1u ? w >> 12 : w & 4095u;
    return (float2((float)(w & 63u), (float)(w >> 6)) - 32.0f) / 4.0f;
}
float ground(KilnContext c, float a, float r)
{
    float x = frac(a / Tau + 1.0f) * 14.0f;
    uint i = (uint)x % 14u;
    float2 l = lerp(lies(c, i), lies(c, (i + 1u) % 14u), smoothstep(0.0f, 1.0f, frac(x)));
    return r < Stands ? l.x * r / Stands : lerp(l.x, l.y, min((r - Stands) / (Wide - Stands), 1.3f));
}
float3 way(float a) { return float3(sin(a), 0.0f, cos(a)); }           // bearing 0 is +z, and on to +x
float3 at(KilnContext c, float a, float r, float y) { return c.origin + way(a) * r + float3(0.0f, ground(c, a, r) + y, 0.0f); }

// ---- where the camera is: its bearing, how far from the middle, and how much a piece near it is needed
float3 camera(KilnContext c)
{
    float2 to = c.cameraPosition.xz - c.origin.xz;
    float r = length(to);
    return float3(r > 0.01f ? atan2(to.x, to.y) : 0.0f, r, 0.0f);
}
// Of the pieces of a layer, a share lies all round the ring and the rest only on the part of it that is near the camera: `all` such parts make the circle. Each of these has its own fixed place on the ring;
// as the camera goes round, places at one end are given up and those at the other end taken, thinned out there so that nobody sees it.
struct Place { float a; uint seed; float seen; bool near_; };
Place place(KilnContext c, float parts)
{
    Place p;
    float all = many(c), close = floor(all * c.user1.x + 0.5f), rest = all - close;
    float4 r = own(c, 0u);
    if ((float)c.index < rest) {
        p.a = Tau * ((float)c.index + 0.7f * r.x) / max(rest, 1.0f); p.seed = c.index; p.seen = 1.0f; p.near_ = false;
        return p;
    }
    float j = (float)c.index - rest, cell = Tau / (parts * close);
    float3 k = camera(c);
    float n = k.x / cell, mine = j + close * floor((n - j) / close + 0.5f);          // the one of its places that is nearest to the camera
    float count = parts * close, turn = mine - count * floor(mine / count);
    p.seed = 4096u + (uint)(turn + 0.5f);
    float4 h = mixes(p.seed * 7919u + layer(c) + asuint(c.origin.x));
    p.a = (mine + 0.7f * h.x) * cell; p.near_ = true;
    p.seen = (1.0f - smoothstep(0.34f, 0.49f, abs(mine - n) / close)) * smoothstep(4.0f, 8.0f, k.y);      // in the middle no part of it is near
    return p;
}
float4 its(KilnContext c, Place p, uint more) { return mixes(p.seed * 7919u + layer(c) + asuint(c.origin.x) + asuint(c.origin.z) * 31u + more * 15485863u); }

struct Piece { float3 at; float3 way; float turn; float heat; float2 size; float alpha; float round; float pick; };

// Smoke, dark red, orange, yellow, nearly white: the colours of her other fire (cloud.hlsl).
float3 heat(float q)
{
    q = saturate(q);
    float3 a = float3(0.030f, 0.014f, 0.010f), b = float3(0.42f, 0.032f, 0.006f), d = float3(1.9f, 0.23f, 0.018f), e = float3(3.0f, 0.78f, 0.07f), f = float3(3.6f, 1.9f, 0.55f);
    return q < 0.25f ? lerp(a, b, q * 4.0f) : q < 0.5f ? lerp(b, d, q * 4.0f - 1.0f) : q < 0.75f ? lerp(d, e, q * 4.0f - 2.0f) : lerp(e, f, q * 4.0f - 3.0f);
}
// Far away there is less of it: first every other small thing goes, then all of them.
void thins(inout KilnLook l, KilnContext c)
{
    float away = distance(c.cameraPosition, c.origin), half_ = 1.0f - smoothstep(80.0f, 100.0f, away), none = 1.0f - smoothstep(170.0f, 210.0f, away);
    if (!carries(c)) l.alpha *= (c.index & 1u) == 1u ? half_ : none;
    if (l.alpha <= 0.004f) l.visible = false;
}
