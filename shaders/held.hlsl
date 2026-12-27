// A glow that a thing carries with it: it is where the effect is, however fast that moves. Without this a particle stays in the world where it was born.
//
// An effect that is stopped, or whose thing is gone, lets what is there live to its end, and this would hang in the air as long. So whoever plays it
// counts in number0, from 1 to 4 and round again, about ten times a second (ArmorShow). When the count stands still the glow fades, and is gone soon
// after; when it goes on in time it is back. An effect in which nobody counts lives as long as its block says.
#include "kiln_hooks.hlsl"

static const float Quiet = 0.3f;    // seconds without a count after which it begins to fade
static const float Dark = 0.5f;     // and after which nothing of it is left
static const float Gone = 5.0f;     // and after which it doesn't come back
static const float Whole = 8.0f;    // more than any of them: the seconds are the part behind the point of what the particle keeps, the count that before it

float quiet(KilnSprite s) { return frac(s.aux) * Whole; }

void held(inout KilnSprite s, KilnContext c)
{
    s.position = c.origin;
    s.velocity = float3(0.0f, 0.0f, 0.0f);
    float count = c.numbers0.x;
    if (count != floor(s.aux)) s.aux = count;
    else if (count > 0.0f) s.aux += min(c.dt, 0.05f) / Whole;   // a picture that took long is no silence
    if (quiet(s) > Gone) s.alive = false;
}

void look(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float left = saturate((Dark - quiet(s)) / (Dark - Quiet));
    l.alpha *= left;
    if (left <= 0.0f) l.visible = false;
}

#define KILN_UPDATE held
#define KILN_DRAW look
#include "kiln_hooks_main.hlsl"
