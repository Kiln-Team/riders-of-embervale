// The air round a dragon in flight (blocks/dragon-air.vfx.json): what rushes past her rider, vapour off her wings and thick lines off their tips, the cone of a dive, the ring as her wings slam open, the air
// that a stroke presses down and the wall of it that a boost throws back. She is twenty tons: broad vapour that swells and stays, no fine lines.
//
// Everything hangs where she stands and turns with her; her wing tips come from the code at every picture (src/Dragon/Own/OwnInTheAir.cs):
//   color's alpha   how strong it is now, 0 none; what comes once has 1
//   number0         her speed, metres a second
//   number1         how hard it is, 0 to 1, for what comes once
//   number2..4      the tip of her left wing, in metres to her right, up, ahead; number5..7 the right one
//
// The block's own alpha is 0: without this shader nothing is seen.
//
//   user0.x  what it is (below); user0.y its alpha at its strongest; user0.z, w  how wide where it begins and where it ends, metres
//   user1.x  how long, metres (0: as wide as long)
//
//   what it is                       user1.y                    user1.z                     user1.w
//    0 stands in her way             nearest to her way         farthest                    so far ahead it is laid
//    1 clings to her wings           pulled off, metres         -                           -
//    2 streams off their edge        so much of her speed       and loses it (1 / s)        swells sideways, metres a second
//    3 a line off a tip              side: -1 left, 1 right     drifts, metres a second    and stops drifting (1 / s)
//    4 the cone                      from (her ahead)           to                          how wide at its end
//    5 the ring                      from                       to                          how many
//    6 pressed down by a stroke      metres a second            so much of her speed        loses it (1 / s)
//    7 thrown back                   so much of her speed       outwards, metres a second   loses it (1 / s)
#include "kiln_hooks.hlsl"

static const float Pi = 3.14159265f;
// The middle of her body over where she stands, and her shoulder.
static const float3 MIDDLE = float3(0.0f, 3.3f, 0.45f), SHOULDER = float3(1.3f, 3.5f, 0.6f);
// Metres before the camera within which nothing is drawn, and from which it is in full; the same for how far it is beside the straight line from there to her; and from how far off nobody rides her who looks at her.
static const float NEAR = 1.5f, CLEAR = 7.0f, SIGHT = 1.6f, SIGHT_CLEAR = 4.0f, STRANGERS = 34.0f;
// How far above and below the middle of the picture nothing rushes past, and from where on all of it does: the tangent of the angle to the way the camera looks. To its sides WIDER times as far.
static const float MIDDLE_ENDS = 0.17f, EDGE_BEGINS = 0.40f, WIDER = 1.5f;
static const float3 MIST = float3(0.95f, 0.97f, 1.0f);

float4 mixes(uint seed)                 // four numbers out of one, 0 to 1
{
    uint4 h = seed + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}
float4 own(KilnSprite s) { return mixes(s.rng); }                  // nothing is drawn from it after its birth, so these stay the particle's own

bool is(KilnContext c, float what) { return abs(c.user0.x - what) < 0.5f; }
float strong(KilnContext c) { return saturate(c.play.alpha); }
float speed(KilnContext c) { return c.numbers0.x; }
float hard(KilnContext c) { return c.numbers0.y > 0.001f ? saturate(c.numbers0.y) : 1.0f; }
float3 hers(KilnContext c, float3 way) { return kiln_rotate(c.rotation, way); }
float3 ahead(KilnContext c) { return hers(c, float3(0.0f, 0.0f, 1.0f)); }
float3 at(KilnContext c, float3 place) { return c.origin + hers(c, place) * c.scale; }

// A place on her wing in her own axes: `out_` of the way from her shoulder to the tip, `back` of the way from its front edge to the one behind.
float3 wing(KilnContext c, float side, float out_, float back)
{
    float3 tip = side < 0.0f ? float3(c.numbers0.zw, c.numbers1.x) : c.numbers1.yzw;
    if (dot(tip, tip) < 1.0f) tip = float3(18.6f * side, 4.4f, -0.6f);
    float3 p = lerp(float3(SHOULDER.x * side, SHOULDER.yz), tip, out_);
    p.z += 1.3f * sin(Pi * out_) - back * 5.4f * (1.0f - out_ * out_);
    return p;
}

// A way through the piece's middle, as the picture shows it at that distance: Kiln turns a strip by the camera's direction alone (trail.hlsl says why).
float3 seen(float3 middle, float3 way, KilnContext c)
{
    float3 ray = middle - c.cameraPosition;
    float deep = dot(ray, c.cameraForward);
    return deep > 0.3f ? way - ray * (dot(way, c.cameraForward) / deep) : float3(0.0f, 0.0f, 0.0f);
}
void keeps(inout KilnSprite s, float3 way) { s.roll = way.x; s.spin = way.y; s.aux = way.z; }       // where a sprite keeps its roll and its turning
float3 kept(KilnSprite s) { return float3(s.roll, s.spin, s.aux); }
bool strip(KilnContext c) { return c.user1.x > 0.0f; }

// The ring of a pull-out: how far out it is, and which way a piece of it goes from the way she flew.
float ring(KilnContext c, float age) { return c.user1.y + (c.user1.z - c.user1.y) * (0.62f + 0.38f * hard(c)) * (1.0f - exp(-age / 0.42f)) + 3.0f * age; }
float3 around(KilnSprite s, KilnContext c, float3 way)
{
    float3 z = dot(way, way) > 0.01f ? normalize(way) : float3(0.0f, 0.0f, 1.0f);
    float3 x = normalize(cross(abs(z.y) < 0.95f ? float3(0.0f, 1.0f, 0.0f) : float3(1.0f, 0.0f, 0.0f), z)), y = cross(z, x);
    float a = 2.0f * Pi * ((float)c.index + 0.7f * own(s).x) / max(c.user1.w, 1.0f);
    return x * cos(a) + y * sin(a);
}

float3 conical(KilnSprite s, KilnContext c, float t)
{
    float4 r = own(s);
    float a = 2.0f * Pi * r.x + 0.5f * t, wide = 1.3f + c.user1.w * pow(t, 0.8f) * (0.85f + 0.3f * r.y);
    return at(c, float3(1.45f * wide * cos(a), MIDDLE.y + wide * sin(a), lerp(c.user1.y, c.user1.z, t)));
}
float3 clings(KilnSprite s, KilnContext c)
{
    float4 r = own(s);
    float t = saturate(s.age / s.life), side = r.w < 0.5f ? -1.0f : 1.0f;
    float3 p = wing(c, side, 0.14f + 0.84f * sqrt(r.x), 0.75f * r.y);
    return at(c, p + float3(0.0f, 0.8f + 0.7f * r.z + 0.6f * t, -c.user1.y * t * t));
}

void lay(inout KilnSprite s, KilnContext c)
{
    float much = strong(c), fast = speed(c);
    float3 z = ahead(c);
    s.velocity = float3(0.0f, 0.0f, 0.0f);
    if (c.user0.x < 4.5f) s.alive = much > 0.015f && fast > 1.0f && kiln_random(s) < 0.3f + 0.7f * much;      // as strong as it is, so many of them
    if (is(c, 0.0f)) {
        // Well ahead and all round her way, never on it: she flies through them.
        float a = kiln_random_range(s, 0.0f, 2.0f * Pi), far = lerp(c.user1.y, c.user1.z, sqrt(kiln_random(s)));
        s.position = at(c, MIDDLE + float3(cos(a) * 1.25f, sin(a), 0.0f) * far) + z * (c.user1.w * kiln_random_range(s, 0.5f, 1.0f));
        s.life = min(s.life, (c.user1.w + 24.0f) / max(fast, 8.0f));
        keeps(s, z);
    } else if (is(c, 1.0f)) {
        s.position = clings(s, c);
    } else if (is(c, 2.0f)) {
        float side = kiln_random(s) < 0.5f ? -1.0f : 1.0f, out_ = 0.16f + 0.82f * kiln_random(s);
        s.position = at(c, wing(c, side, out_, 1.0f) + float3(0.0f, 0.2f, 0.0f)) - z * (fast * c.dt * kiln_random(s));
        s.velocity = z * (fast * c.user1.y);
        keeps(s, z);
    } else if (is(c, 3.0f)) {
        s.position = at(c, wing(c, c.user1.y, 1.0f, 0.0f)) - z * (fast * c.dt * kiln_random(s));
        // Round pieces, close together: a tip swings up and down thirty metres a second, so its line goes another way than she does.
        s.velocity = z * (fast * 0.10f) + (float3(kiln_random(s), kiln_random(s), kiln_random(s)) - float3(0.5f, 0.4f, 0.5f)) * (2.0f * c.user1.z);
    } else if (is(c, 4.0f)) {
        s.position = conical(s, c, 0.0f);
    } else if (is(c, 5.0f)) {
        s.velocity = z * max(fast * 0.80f, 6.0f);       // it stays with her for a moment: she flies out of it, and the rider through it
        s.position = at(c, MIDDLE) + around(s, c, s.velocity) * ring(c, 0.0f);
    } else if (is(c, 6.0f)) {
        float side = kiln_random(s) < 0.5f ? -1.0f : 1.0f, out_ = 0.12f + 0.86f * sqrt(kiln_random(s));
        s.position = at(c, wing(c, side, out_, kiln_random(s)) - float3(0.0f, 0.7f, 0.0f));
        s.velocity = z * (fast * c.user1.z) + hers(c, float3(side * (1.0f + 3.0f * kiln_random(s)), -c.user1.y * (0.55f + 0.45f * hard(c)) * kiln_random_range(s, 0.6f, 1.1f), 0.0f));
    } else {
        float a = kiln_random_range(s, 0.0f, 2.0f * Pi), far = lerp(3.0f, 15.0f, sqrt(kiln_random(s)));
        float3 out_ = hers(c, float3(cos(a), 0.7f * sin(a), 0.0f));
        s.position = at(c, MIDDLE + float3(0.0f, 0.0f, kiln_random_range(s, -5.0f, 4.0f))) + out_ * far;
        s.velocity = z * (fast * c.user1.y) + out_ * (c.user1.z * kiln_random_range(s, 0.5f, 1.0f));
        if (strip(c)) keeps(s, z);
    }
}

void hold(inout KilnSprite s, KilnContext c)
{
    if (strip(c)) {
        // Kiln has moved and turned it by what is no speed and no turning here: a strip's velocity is how it is drawn. Its own way is worked out from its age.
        s.position -= s.velocity * c.dt;
        s.roll -= s.spin * c.dt;
        float3 way = kept(s);
        float4 r = own(s);
        if (is(c, 2.0f)) {
            s.position += way * (speed(c) * c.user1.y * exp(-c.user1.z * s.age) * c.dt);
            s.position += float3(sin(6.0f * r.x + 2.1f * s.age), 0.45f + 0.5f * r.y, cos(6.0f * r.z + 1.7f * s.age)) * (c.user1.w * c.dt);
        } else if (is(c, 4.0f)) {
            float t = saturate(s.age / s.life);
            s.position = conical(s, c, t);
            way = normalize(conical(s, c, t + 0.06f) - s.position + ahead(c) * -0.01f);
        } else if (is(c, 7.0f)) {
            s.position += way * (speed(c) * c.user1.y * exp(-c.user1.w * s.age) * c.dt);
        }
        float long_ = c.user1.x * (is(c, 0.0f) ? 0.5f + 0.5f * strong(c) : 0.75f + 0.5f * r.w);
        s.velocity = seen(s.position, way * long_, c);
    } else if (is(c, 1.0f)) s.position = clings(s, c);
    else if (is(c, 4.0f)) s.position = conical(s, c, saturate(s.age / s.life));
    else if (is(c, 5.0f)) {
        s.position += around(s, c, s.velocity) * (ring(c, s.age) - ring(c, max(s.age - c.dt, 0.0f)));
        s.velocity *= exp(-0.7f * c.dt);
    } else s.velocity = s.velocity * exp(-c.user1.w * c.dt) + float3(0.0f, 0.5f * c.dt, 0.0f);
    // Behind the camera it is seen by nobody any more.
    if (dot(s.position - c.cameraPosition, c.cameraForward) < -6.0f && distance(c.origin, c.cameraPosition) < STRANGERS) s.alive = false;
}

// 0 where it would stand right before the eye, or between it and her.
float clear(float3 place, KilnContext c)
{
    float deep = dot(place - c.cameraPosition, c.cameraForward);
    float3 way = at(c, MIDDLE) - c.cameraPosition;
    float far = length(way), beside = SIGHT_CLEAR;
    if (far < STRANGERS) {
        float along = saturate(dot(place - c.cameraPosition, way) / max(far * far, 0.01f));
        beside = length(place - c.cameraPosition - way * along) + 3.0f * smoothstep(0.75f, 1.0f, along);        // off her own back it may rise
    }
    return smoothstep(SIGHT, SIGHT_CLEAR, beside) * smoothstep(NEAR, CLEAR, deep);
}

// 0 in the middle of the picture, 1 towards its edges.
float edge(float3 place, KilnContext c)
{
    float3 ray = place - c.cameraPosition;
    float deep = max(dot(ray, c.cameraForward), 0.01f), side = dot(ray, cross(c.cameraUp, c.cameraForward)) / WIDER, up = dot(ray, c.cameraUp);
    return smoothstep(MIDDLE_ENDS, EDGE_BEGINS, sqrt(side * side + up * up) / deep);
}

void show(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float4 r = own(s);
    float t = saturate(s.age / s.life), deep = dot(s.position - c.cameraPosition, c.cameraForward);
    float wide = lerp(c.user0.z, c.user0.w, is(c, 5.0f) || is(c, 6.0f) ? 1.0f - exp(-3.0f * t) : sqrt(t)) * (0.75f + 0.5f * r.y);
    float alpha = c.user0.y * (0.6f + 0.4f * r.z) * clear(s.position, c);
    float much = c.user0.x < 4.5f ? strong(c) : 1.0f;
    if (is(c, 0.0f)) alpha *= sqrt(much) * smoothstep(0.0f, 0.2f, t) * edge(s.position, c);
    else if (is(c, 1.0f)) alpha *= much * smoothstep(0.0f, 0.2f, t) * (1.0f - t * t);
    else if (is(c, 2.0f)) alpha *= much * smoothstep(0.0f, 0.10f, t) * (1.0f - t) * (1.0f - t);
    else if (is(c, 3.0f)) alpha *= much * smoothstep(0.0f, 0.04f, t) * pow(1.0f - t, 1.4f);
    else if (is(c, 4.0f)) alpha *= much * smoothstep(0.0f, 0.22f, t) * (1.0f - t);
    else if (is(c, 5.0f)) alpha *= (0.35f + 0.65f * hard(c)) * smoothstep(0.0f, 0.04f, t) * pow(1.0f - t, 1.5f);
    else if (is(c, 6.0f)) alpha *= (0.25f + 0.75f * hard(c)) * smoothstep(0.0f, 0.14f, t) * pow(1.0f - t, 1.6f);
    else alpha *= smoothstep(0.0f, 0.10f, t) * (1.0f - t);
    l.color = MIST;
    if (strip(c)) {
        float far = length(s.velocity);
        if (far < 0.0001f) {
            l.visible = false;
            return;
        }
        wide = min(wide, far * 0.55f);                      // looked at along its way it is short: it stays a strip
        float drawn = max(wide, deep * 0.0024f);            // thinner than the picture's points it would sparkle: it stays as wide as one, and gets fainter
        l.scale = float3(drawn, max(far, drawn), drawn);
        alpha *= wide / drawn;
    } else l.scale = float3(wide, wide, wide);
    // A piece as big as the picture is a fog before the eye, and dear.
    alpha *= 1.0f - (is(c, 5.0f) ? smoothstep(0.5f, 1.1f, wide / max(deep, 0.5f)) : smoothstep(0.35f, 0.85f, wide / max(deep, 0.5f)));
    l.alpha = alpha;
    l.visible = alpha > (wide > 0.5f ? 0.025f : 0.004f);       // a broad piece costs as much when nobody sees it
}

#define KILN_SPAWN lay
#define KILN_UPDATE hold
#define KILN_DRAW show
#include "kiln_hooks_main.hlsl"
