// The fine white line that the tip of a pegasus's wing leaves in the air.
//
// Each of the block's three emitters lets exactly one particle go in every picture (a loop shorter than any picture, with a burst of one). A
// particle is a piece of the way the tip has gone: laid once, it stays where it is, widens and thins out. It waits for three places of the tip, and
// is then the curve from half way between the first two to half way between the last two. So the pieces are one smooth line, end to end, at any
// frame rate and however the wing turns. Where the way is straight the first emitter's piece is all of it and the other two let theirs die; in a
// roll each has a third. Until its curve is known, the first emitter's piece is drawn straight up to the tip.
//
// A piece is drawn as a flat strip that faces the picture, and Kiln turns it by the camera's direction alone. For a line that runs towards the
// eye that is the wrong way: seen from behind, both lines run past the camera. So the strip goes where the piece is SEEN, and for that the hook
// has to know where the camera is. Code tells it at every picture (src/AirTrails.cs), through the numbers a running effect has:
//
//   size, speed, brightness   the camera's place: metres / 2048 + 4, for x, y, z
//   color                     red, green, blue: the way it looks, (x + 1) / 2; alpha: how strong the line is that is laid now, 0 none
//
// So none of the four means here what its name says. The block's own alpha is 0: without this shader nothing is seen.
//
//   user0: width where it is laid and where it is gone, in metres; seconds that the faintest and the strongest line lasts
//   user1: alpha of the strongest line; least width for each metre of distance (a line thinner than the picture's points would sparkle);
//          which third of a curve this emitter lays: 0, 1 or 2
#include "kiln_hooks.hlsl"

// Added to a piece's life while it waits: three times when it is born, twice with its first place, once with its second.
static const float WAITS = 1000.0f;
// Metres in one picture that are no flight: the horse was moved, or the game stood still.
static const float JUMP = 6.0f;
// So much of its length a piece reaches over each end, where it fades and its neighbour comes: a joint that is off by a point isn't seen.
// JOINT in art/vfx/make_textures.py is the same number.
static const float REACH = 0.12f;
// Metres from the camera at which a line is gone, and from which it is seen in full.
static const float NEAR = 1.2f, CLEAR = 3.2f;

float3 eye(KilnContext c) { return (float3(c.play.size, c.play.speed, c.play.brightness) - 4.0f) * 2048.0f; }
float3 ahead(KilnContext c)
{
    float3 way = c.play.tint * 2.0f - 1.0f;
    float far = length(way);
    return far > 0.5f ? way / far : float3(0.0f, 0.0f, 1.0f);
}

// A way through the piece's middle, as the picture shows it at that distance. Kiln turns the strip by "velocity", and `thin` takes its length from it.
float3 seen(float3 middle, float3 way, KilnContext c)
{
    float3 look = ahead(c);
    float3 ray = middle - eye(c);
    float deep = dot(ray, look);
    return deep > 0.3f ? way - ray * (dot(way, look) / deep) : float3(0.0f, 0.0f, 0.0f);
}

void lay(inout KilnSprite s, KilnContext c)
{
    float strong = saturate(c.play.alpha);
    bool told = !(c.play.size == 1.0f && c.play.speed == 1.0f && c.play.brightness == 1.0f);
    s.position = c.origin;
    s.velocity = float3(0.0f, 0.0f, 0.0f);
    s.roll = 0.0f;
    s.spin = 0.0f;
    s.aux = 0.0f;
    s.life = lerp(c.user0.z, c.user0.w, strong) + 3.0f * WAITS;     // it keeps the strength it was laid with: a fast line stays when the horse slows down
    s.alive = told && strong > 0.02f;
}

void hold(inout KilnSprite s, KilnContext c)
{
    if (s.life > 2.5f * WAITS) {                     // its own first picture: the tip is still where it was laid
        s.life -= WAITS;
        return;
    }
    // Kiln has moved and turned it by what is no speed and no turning here.
    s.position -= s.velocity * c.dt;
    s.roll -= s.spin * c.dt;
    float3 way = float3(s.roll, s.spin, s.aux);
    float3 shown;
    if (s.life > 1.5f * WAITS) {
        way = c.origin - s.position;
        s.position += way * 0.75f;                   // the middle of the second half
        shown = c.user1.z < 0.5f ? way * 0.5f : float3(0.0f, 0.0f, 0.0f);
        s.life -= WAITS;
        s.alive = length(way) < JUMP;
    } else {
        if (s.life > 0.5f * WAITS) {
            float3 corner = s.position + way * 0.25f;
            float3 next = c.origin - corner;
            float a = length(way), b = length(next);
            // A little more than two degrees between the two ways: a curve.
            bool bends = a * b > 1.0e-6f && length(cross(way, next)) > 0.04f * a * b;
            float from = bends ? c.user1.z / 3.0f : 0.0f;
            float to = bends ? (c.user1.z + 1.0f) / 3.0f : 1.0f;
            float3 begins = corner - way * (0.5f * (1.0f - from) * (1.0f - from)) + next * (0.5f * from * from);
            float3 ends = corner - way * (0.5f * (1.0f - to) * (1.0f - to)) + next * (0.5f * to * to);
            way = ends - begins;
            s.position = (begins + ends) * 0.5f;
            s.life -= WAITS;
            s.alive = b < JUMP && length(way) > 0.0002f && (bends || c.user1.z < 0.5f);
        }
        shown = way;
    }
    s.roll = way.x;
    s.spin = way.y;
    s.aux = way.z;
    s.velocity = seen(s.position, shown, c);
}

void thin(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float far = length(s.velocity);
    float deep = dot(s.position - eye(c), ahead(c));
    if (far < 0.0001f || deep < NEAR) {
        l.visible = false;
        return;
    }
    float life = s.life > 0.5f * WAITS ? s.life - WAITS : s.life;
    float strong = saturate((life - c.user0.z) / max(c.user0.w - c.user0.z, 0.001f));
    float old = saturate(s.age / life);
    float wide = lerp(c.user0.x, c.user0.y, old);
    float drawn = max(wide, deep * c.user1.y);
    float left = 1.0f - old;
    l.scale = float3(drawn, far * (1.0f + 2.0f * REACH), drawn);
    l.color = float3(0.86f, 0.90f, 0.95f);
    l.alpha = c.user1.x * strong * (wide / drawn) * left * sqrt(left) * smoothstep(NEAR, CLEAR, deep);
}

#define KILN_SPAWN lay
#define KILN_UPDATE hold
#define KILN_DRAW thin
#include "kiln_hooks_main.hlsl"
