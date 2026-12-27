// The trail of a lump of burning pitch (blocks/dragon.vfx.json, "dragon-gob"): each flame stays where the lump was as it came out, with its foot to the lump and its tip back along the way, and laps over the next. So it is one flame from the first moment.
//   user0.x  what a piece is + 256 if it carries the look       user0.y  how long it is drawn, times its width       user0.z  how fast it drifts apart, metres a second
//   what a piece is     0 a flame of the trail       1 the hot heart of it, right behind the lump
#include "kiln_hooks.hlsl"

float3 back(KilnSprite s, KilnContext c) { float3 d = s.position - c.origin; float l = length(d); return l > 0.02f ? d / l : float3(0.0f, 1.0f, 0.0f); }       // from the lump to the piece

void begin(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s);
    s.velocity = kiln_curl(s.position * 1.7f + s.aux * 9.0f, 0.0f) * c.user0.z + float3(0.0f, 0.5f * c.user0.z, 0.0f);
}
void flow(inout KilnSprite s, KilnContext c) { }
void shows(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float3 across = cross(c.cameraUp, c.cameraForward), way = back(s, c);
    float side = dot(way, across), up = dot(way, c.cameraUp), seen = sqrt(side * side + up * up);
    l.roll = seen > 0.05f ? atan2(-side, up) : 0.0f;
    // Seen along its way it is a ball of flame, from the side it is long.
    // Right at the lump there is no way back yet: it is small and round there, and the lump's own glow covers it.
    float gone = distance(s.position, c.origin), long_ = seen * smoothstep(0.25f, 1.1f, gone);
    l.scale.y *= lerp(1.0f, c.user0.y, long_);
    l.scale *= lerp(0.55f, 1.0f, smoothstep(0.1f, 0.9f, gone));
    l.scale.x *= 0.85f + 0.3f * s.aux;
    float away = distance(c.cameraPosition, c.origin);
    l.alpha *= 1.0f - smoothstep(150.0f, 210.0f, away) * (c.user0.x > 255.5f ? 0.0f : 1.0f);
    if (l.alpha <= 0.004f) l.visible = false;
}

#define KILN_SPAWN begin
#define KILN_UPDATE flow
#define KILN_DRAW shows
#include "kiln_hooks_main.hlsl"
