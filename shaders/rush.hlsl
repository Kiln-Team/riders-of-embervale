// What rushes past the rider of a fast pegasus: thin lines and shreds of mist that stand still in the air, lines that shoot past as a boost begins,
// and the vapour over the roots of its wings in the fast dive.
//
// They are laid well ahead and all round the way, never on it, and the pegasus flies through them. Nothing of it may stand between the camera and
// the animal, or right before the eye: so this hook, like trail.hlsl, is told at every picture where the camera is, through the numbers a running
// effect has (src/AirTrails.cs). And the middle of the picture stays clear, where the rider looks and aims: speed is seen at its edges.
//
//   size, speed, brightness   the camera's place: metres / 2048 + 4, for x, y, z
//   color                     red, green, blue: the way it looks, (x + 1) / 2; alpha: how strong it is now, 0 none
//
// The block's own alpha is 0: without this shader nothing is seen.
//
//   user0: what it is (0 lines, 1 shreds, 2 vapour, 3 lines of a boost), nearest and farthest from the way in metres, how far ahead it is laid in metres
//   user1: alpha at its strongest, width in metres, length in metres (0: as wide as long), flight speed at full strength in metres per second
#include "kiln_hooks.hlsl"

static const float VAPOUR = 2.0f, GUST = 3.0f;
// The flight's speed where these begin to be seen (AirBurst.From in src/AirBursts.cs).
static const float SLOWEST = 22.0f;
// Metres a second at which the lines of a boost come towards the rider, on top of the flight's speed.
static const float SHOOTS = 26.0f;
// Metres from the camera, and from the straight line between it and the animal, within which nothing is drawn, and from which it is in full.
static const float NEAR = 1.6f, CLEAR = 3.8f, SIGHT = 0.9f, SIGHT_CLEAR = 2.2f;
// How far above and below the middle of the picture nothing is drawn, and from where on it is in full: the tangent of the angle to the way the camera looks.
// To its sides that is WIDER times as far, as the picture is.
static const float MIDDLE_ENDS = 0.14f, EDGE_BEGINS = 0.31f, WIDER = 1.45f;
// The middle of the animal over its feet.
static const float MIDDLE = 1.5f;

float3 eye(KilnContext c) { return (float3(c.play.size, c.play.speed, c.play.brightness) - 4.0f) * 2048.0f; }
float3 look(KilnContext c)
{
    float3 way = c.play.tint * 2.0f - 1.0f;
    float far = length(way);
    return far > 0.5f ? way / far : float3(0.0f, 0.0f, 1.0f);
}
bool is(KilnContext c, float what) { return abs(c.user0.x - what) < 0.5f; }
float speed(KilnContext c) { return lerp(SLOWEST, c.user1.w, saturate(c.play.alpha)); }

// A way through the piece's middle, as the picture shows it at that distance (trail.hlsl says why).
float3 seen(float3 middle, float3 way, KilnContext c)
{
    float3 ahead = look(c);
    float3 ray = middle - eye(c);
    float deep = dot(ray, ahead);
    return deep > 0.3f ? way - ray * (dot(way, ahead) / deep) : float3(0.0f, 0.0f, 0.0f);
}

void lay(inout KilnSprite s, KilnContext c)
{
    float strong = saturate(c.play.alpha);
    bool told = !(c.play.size == 1.0f && c.play.speed == 1.0f && c.play.brightness == 1.0f);
    float3 right = kiln_rotate(c.rotation, float3(1.0f, 0.0f, 0.0f));
    float3 up = kiln_rotate(c.rotation, float3(0.0f, 1.0f, 0.0f));
    float3 ahead = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f));
    // As strong as it is, so many of them: the block lays as many as there are at the strongest.
    s.alive = told && strong > 0.02f && kiln_random(s) < 0.25f + 0.75f * strong;
    if (is(c, VAPOUR)) {
        float side = kiln_random(s) < 0.5f ? -1.0f : 1.0f;
        s.position = c.origin + up * kiln_random_range(s, 1.95f, 2.15f) + right * (side * lerp(c.user0.y, c.user0.z, kiln_random(s))) + ahead * kiln_random_range(s, 0.0f, 0.7f);
        s.velocity = ahead * (speed(c) * kiln_random_range(s, 0.74f, 0.90f)) + up * kiln_random_range(s, 0.0f, 0.6f);
        s.aux = strong;
        return;
    }
    float around = kiln_random_range(s, 0.0f, 6.2831853f);
    float far = lerp(c.user0.y, c.user0.z, sqrt(kiln_random(s)));
    s.position = c.origin + up * MIDDLE + (right * cos(around) + up * sin(around)) * far + ahead * (c.user0.w * kiln_random_range(s, 0.45f, 1.0f));
    s.velocity = float3(0.0f, 0.0f, 0.0f);
    // It keeps the way it was laid along where a sprite keeps its roll and its turning.
    s.roll = ahead.x;
    s.spin = ahead.y;
    s.aux = ahead.z;
    if (is(c, GUST)) {
        // All along the way at once, from beside the animal to well ahead of it: it is over in half a second.
        s.position = c.origin + up * MIDDLE + (right * cos(around) + up * sin(around)) * far + ahead * (c.user0.w * kiln_random_range(s, 0.05f, 1.0f));
        return;
    }
    // Until it is well behind the camera.
    s.life = min(s.life, (c.user0.w + 14.0f) / speed(c));
}

void hold(inout KilnSprite s, KilnContext c)
{
    if (is(c, VAPOUR)) return;                       // it flies along
    // Kiln has moved and turned it by what is no speed and no turning here.
    s.position -= s.velocity * c.dt;
    s.roll -= s.spin * c.dt;
    if (is(c, GUST)) s.position -= float3(s.roll, s.spin, s.aux) * (SHOOTS * c.dt);
    float length_ = c.user1.z * (0.45f + 0.55f * saturate(c.play.alpha));
    s.velocity = seen(s.position, float3(s.roll, s.spin, s.aux) * length_, c);
}

// 0 where it would stand before the eye or between it and the animal.
float clear(float3 at, KilnContext c)
{
    float3 from = eye(c), to = c.origin + float3(0.0f, MIDDLE, 0.0f);
    float3 way = to - from;
    float along = saturate(dot(at - from, way) / max(dot(way, way), 0.01f));
    float beside = length(at - from - way * along);
    return smoothstep(SIGHT, SIGHT_CLEAR, beside) * smoothstep(NEAR, CLEAR, dot(at - from, look(c)));
}

// 0 in the middle of the picture, 1 towards its edges.
float edge(float3 at, KilnContext c)
{
    float3 ray = at - eye(c), ahead = look(c);
    float deep = max(dot(ray, ahead), 0.01f);
    float level = length(ahead.xz);
    float3 off = ray - ahead * deep;
    float side = level > 0.05f ? dot(off, float3(ahead.z, 0.0f, -ahead.x)) / level : 0.0f;
    float beside = sqrt(max(dot(off, off) - side * side * (1.0f - 1.0f / (WIDER * WIDER)), 0.0f));
    return smoothstep(MIDDLE_ENDS, EDGE_BEGINS, beside / deep);
}

void show(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float own = frac(abs(s.life * 41.7f + s.rng * 2.3283064e-10f) + 0.13f);
    float t = saturate(c.t);
    l.color = float3(0.86f, 0.90f, 0.95f);
    if (is(c, VAPOUR)) {
        float wide = lerp(c.user1.y * 0.45f, c.user1.y, sqrt(t)) * (0.7f + 0.6f * own);
        l.scale = float3(wide, wide, wide);
        l.alpha = c.user1.x * s.aux * smoothstep(0.0f, 0.15f, t) * (1.0f - t) * smoothstep(NEAR * 0.5f, CLEAR * 0.6f, dot(s.position - eye(c), look(c)));
        return;
    }
    float far = length(s.velocity);
    float deep = dot(s.position - eye(c), look(c));
    if (far < 0.0001f || deep < NEAR) {
        l.visible = false;
        return;
    }
    // Far ahead one looks along them, and they are short: they stay slender, or a shred of mist would be a little cloud there.
    float wide = min(c.user1.y * (0.6f + 0.8f * own), far * 0.36f);
    // A line thinner than the picture's points would sparkle: it stays as wide as one and gets fainter instead.
    float drawn = max(wide, deep * 0.0024f);
    l.scale = float3(drawn, max(far, drawn), drawn);
    l.alpha = c.user1.x * saturate(c.play.alpha) * (0.45f + 0.55f * own) * (wide / drawn) * smoothstep(0.0f, 0.12f, t) * clear(s.position, c) * edge(s.position, c);
}

#define KILN_SPAWN lay
#define KILN_UPDATE hold
#define KILN_DRAW show
#include "kiln_hooks_main.hlsl"
