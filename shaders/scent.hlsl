// A scent one can follow: thin threads over the ground that move towards what is being smelled, brighter in a pulse that runs the same way.
//
// The trail is laid in pieces from the nose to the find, each turned with its +z towards the next. A piece's particles are all born at once,
// so their age is the piece's. The pulse passes a piece that lies further on later: because it is laid later, or because the code says in
// number0 how many metres it lies from the nose. Either is enough, both together only make the pulse slower.
//
//   user0: half the length of a piece, half its width, lowest and highest place over the ground (all in metres)
//   user1: seconds from one pulse to the next, metres a second the pulse runs by number0, how much light is left between two pulses (0..1),
//          how wide the picture is for its height (1: a round mote)
#include "kiln_hooks.hlsl"

void lay(inout KilnSprite s, KilnContext c)
{
    float speed = length(s.velocity);
    float side = kiln_random_range(s, -1.0f, 1.0f);
    float3 at = float3(side * c.user0.y, kiln_random_range(s, c.user0.z, c.user0.w), kiln_random_range(s, -1.0f, 1.0f) * c.user0.x);
    s.position = c.origin + kiln_rotate(c.rotation, at) * c.scale;
    s.velocity = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f)) * speed;
    s.aux = kiln_random(s);
}

void sway(inout KilnSprite s, KilnContext c)
{
    // From side to side and a little up and down, never against the way it goes: it has to be read as one direction.
    float3 across = kiln_rotate(c.rotation, float3(1.0f, 0.0f, 0.0f));
    float at = s.age * 1.9f + 6.2831853f * s.aux;
    s.position += (across * cos(at) * 0.16f + float3(0.0f, cos(at * 0.73f) * 0.05f, 0.0f)) * c.scale * c.dt;
}

void pulse(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float at = s.age / c.user1.x - c.numbers0.x / (c.user1.x * c.user1.y);
    float wave = 0.5f + 0.5f * cos(6.2831853f * at);
    wave *= wave;
    l.color *= lerp(c.user1.z, 1.0f, wave);
    l.scale *= (0.7f + 0.6f * frac(s.aux * 7.3f)) * lerp(0.9f, 1.1f, wave);
    l.scale.x *= c.user1.w;
    if (c.user1.w >= 1.0f)      // the round motes have no direction
        return;
    // "align": "velocity" turns the picture along the velocity as the camera's axes have it, without perspective: a thread that runs away
    // from the camera beside its middle then lies across the trail. Here it is turned, and shortened, the way it really runs.
    float3 to = s.position - c.cameraPosition;
    float3 right = cross(c.cameraUp, c.cameraForward);
    float depth = max(dot(to, c.cameraForward), 0.5f);
    float3 way = kiln_rotate(c.rotation, float3(0.0f, 0.0f, 1.0f));
    float2 seen = float2(dot(way, right) - dot(to, right) / depth * dot(way, c.cameraForward),
                         dot(way, c.cameraUp) - dot(to, c.cameraUp) / depth * dot(way, c.cameraForward));
    float long_ = length(seen);
    if (long_ > 0.02f)
        l.roll = atan2(-seen.x, seen.y);
    l.scale.y *= clamp(long_, 0.45f, 1.0f);
}

#define KILN_SPAWN lay
#define KILN_UPDATE sway
#define KILN_DRAW pulse
#include "kiln_hooks_main.hlsl"
