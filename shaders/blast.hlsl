// The blow of her dive: Orbital Strike's impact out of our own mod More Spells (shaders/orbital.hlsl there), smaller, for people who stand 10 to 30 m away: the light, the front of dust, the fire that climbs, the stones
// and the glowing hole (blocks/dragon.vfx.json, "dragon-dive-blow" to "dragon-dive-embers"). Metres and seconds from the blow. Each particle keeps one random number (aux) for life, and its place is a function of it and its age.
// Other than there: all of it is shorter, the fire climbs faster, and the column leaves the ground behind it, so that 2.5 s after the blow one sees her and the ground again. The front (kind 5) is the clock of what each player feels: see front().
#include "kiln_hooks.hlsl"

static const float TAU = 6.28318531f;
static const float Flies = 2.7f, Longer = 0.13f, Lands = 36.0f;         // the seventeen fans of stones: seconds of the first, more of each next, metres

float soft(float f) { f = saturate(f); return f * f * (3.0f - 2.0f * f); }
// Where the front is after so many seconds, from where it starts. Turned round it says when it reaches somebody: -reach / speed * ln(1 - (metres - start) / reach). The view is shaken by that (src/Dragon/Show).
float front(float age, float speed, float reach) { return reach * (1.0f - exp(-age * speed / reach)); }

// How far the cloud has climbed: fast with the fire in it, then slower and slower.
static const float Climbs = 1.05f;      // a second; there .52
float rise(float age) { return 1.0f - exp(-Climbs * age); }

// How far up its foot is, of its height: the column is drawn up into the cloud.
float gone(float4 q, float age) { return q.z > 0.0f ? soft((age - q.z) / 1.3f) * 0.86f : 0.0f; }

// One strike of dry lightning in the ash: where it is at g (0 to 1) along its way over the skin of the cap. id: which, how often before.
float3 bolt(float g, float2 id, float4 p, float4 q, float age)
{
    float h1 = frac(id.x * 0.7549f + id.y * 0.5698f), h2 = frac(id.x * 0.3247f + id.y * 0.8281f), f = rise(age);
    float a = TAU * h1 + (0.35f + 0.5f * h2) * g + 0.30f * (kiln_noise(float3(g * 11.0f, id)) - 0.5f);
    float b = 1.9f * h2 - 1.4f + 1.3f * (g - 0.5f) + 0.9f * (kiln_noise(float3(g * 8.0f + 40.0f, id)) - 0.5f);
    float tube = q.x * (0.32f + 0.68f * f), r = p.y * (0.16f + 0.84f * f) + tube * cos(b);
    return float3(r * cos(a), p.w + p.z * f + tube * 0.82f * sin(b), r * sin(a));
}

// Her crater (src/Dragon/Hunt/HuntGround.cs): the hole she lies in, 9 m wide, and round it a bowl that is deepest under her too. Its rim is a circle whose middle lies half of its radius behind her: it ends where the hole does before her, and she
// climbs out over whole ground. at: metres from under her breast, y the way she looks. wide: the bowl's radius, number0; without one there is only her hole.
float rim(float2 at, float wide) { float c = at.y / max(length(at), 0.001f); return wide * (sqrt(max(1.0f - 0.25f * (1.0f - c * c), 0.0f)) - 0.5f * c); }
float cap(float2 at, float wide, float deep) { float ball = 0.5f * (wide * wide / deep + deep); return max(sqrt(max(ball * ball - dot(at, at), 0.0f)) - (ball - deep), 0.0f); }
float3 crack(float vein, float g, float fork, float4 p, float4 q, float wide)
{
    bool bowl = wide > 5.0f;
    float3 h = float3(vein * 3.1f, g * 5.0f, fork * 7.7f);
    float a = (vein + 0.5f * frac(vein * 0.618f)) * TAU / p.w + fork * q.x * max(g - 0.38f, 0.0f) + q.y * (kiln_noise(h) + 0.4f * kiln_noise(h * 3.1f)) * (0.35f + g);
    float2 way = float2(cos(a), sin(a)); float ends = bowl ? rim(way, wide) : 0.0f, r = max(ends * p.y, 5.4f) * (0.05f + 0.93f * g);
    float2 at = r * way;                                                                    // the veins run out from where her breast struck
    return float3(at.x, 0.12f - max(bowl ? q.z * max(1.0f - r * r / (ends * ends), 0.0f) : 0.0f, cap(at, 4.5f, p.z)), at.y);
}

void seed(inout KilnSprite s, KilnContext c) { s.aux = kiln_random(s); }

void travel(inout KilnSprite s, KilnContext c)
{
    float4 p = c.user0, q = c.user1;
    float u = s.aux, v = frac(u * 127.63f), w = frac(u * 2309.43f);
    float a = TAU * u, t = c.t, age = s.age, r, y;
    float3 tangent;
    if (p.x < 4.5f) {
        // DOME: speed, reach, height share | thickness. The air itself, lit for an instant.
        r = front(age, p.y, p.z) * (1.0f - q.x * w);
        y = r * v * p.w;
        r *= sqrt(1.0f - v * v);
        tangent = float3(cos(a), v, sin(a));
    } else if (p.x < 5.5f) {
        // FRONT: speed, reach, height | start, depth, roll
        float lag = w * w;
        r = q.x + front(age, p.y, p.z) * (1.0f - q.y * lag) + 0.14f * q.x * sin(9.0f * a);
        float lift = soft(age * 1.6f) * (0.35f + 0.65f * lag);
        float b = TAU * v + q.z * age;
        y = p.w * lift * (0.55f + 0.45f * sin(b)) + 0.16f * p.w + age * 0.9f * w;
        r += cos(b) * p.w * 0.45f * lift;
        tangent = float3(cos(a), 0.2f, sin(a));
    } else if (p.x < 6.5f) {
        // CAP: ring radius, rise, roll | tube, start height, spread, crust (fire) or -1 (smoke lit from below)
        float f = rise(age), b = TAU * v - p.w * (1.0f - exp(-1.3f * age));
        float tube = q.x * (0.35f + 0.65f * sqrt(w)) * (0.32f + 0.68f * f);
        a += 0.03f * age;
        r = p.y * (0.16f + 0.84f * f) * (1.0f + q.z * sin(3.0f * a + 1.7f)) + tube * cos(b);
        y = q.y + p.z * f + tube * 0.82f * sin(b);
        tangent = float3(cos(a), 0.5f, sin(a));
    } else if (p.x < 7.5f) {
        // STEM: radius, height, turns a second | start height, foot, leaves the ground from this second on, crust or -1
        float f = frac(v * 0.9f + age * p.w);
        a += 1.6f * f + 0.5f * age;
        r = p.y * (0.45f + 0.55f * w) * (0.55f + 0.45f * f * f + q.y * (1.0f - f) * (1.0f - f) * (1.0f - f));
        y = (q.x + p.z * rise(age)) * lerp(gone(q, age), 1.0f, f);
        tangent = float3(-0.2f * sin(a), 1, 0.2f * cos(a));
    } else if (p.x < 8.5f) {
        // SPARKS: throw, height
        r = p.y * (0.16f + 0.84f * w) * t * (1.6f - 0.6f * t);
        y = p.z * (0.14f + 0.86f * v) * 4.0f * t * (1.0f - t);
        tangent = float3(p.y * (0.16f + 0.84f * w) * cos(a), 4.0f * p.z * (0.14f + 0.86f * v) * (1.0f - 2.0f * t), p.y * (0.16f + 0.84f * w) * sin(a)) / s.life;
    } else if (p.x < 9.5f) {
        // Seventeen fans, each with a heavy leading mass and a curling train of fragments.
        // Phase comes from one seed, so no per-frame jitter or server motion packets.
        float fan = min(16.0f, floor(u * 17.0f));
        float flight = Flies + Longer * fan;
        float lag = p.y * w * w;
        float sec = clamp(age - lag, 0.0f, flight);
        float f = sec / flight;
        float end = Lands + 26.0f * frac(fan * 0.381966f + 0.27f);        // over everybody's head and beyond them: they hurt nobody
        float head = fan * 2.399963f + 0.22f;
        a = head + p.z * (v - 0.5f) + 0.023f * lag * sin(age * 3.0f + u);
        float spread = p.w * (w - 0.5f);
        r = 3.0f + (end - 3.0f + spread) * f * (1.20f - 0.20f * f);
        y = (4.905f + spread * 0.042f) * sec * (flight - sec) + lag * (v - 0.5f);
        tangent = float3(cos(a), 0.8f - 1.6f * f, sin(a));
    } else if (p.x < 10.5f) {
        // A curtain of broken shale. Flight time sets launch speed for constant gravity.
        a += 0.27f * sin(11.0f * a);
        r = min(4.0f, p.y * 0.06f) + p.y * (0.35f + 0.65f * w) * t * (1.34f - 0.34f * t);
        y = 4.905f * age * max(0.0f, s.life - age);
        tangent = float3(cos(a), 1.0f - 2.0f * t, sin(a));
    } else if (p.x < 11.5f) {
        // CRACKS down the hole and the bowl round it: how far out, how deep the hole, veins | forks, wander, how deep the bowl
        float vein = floor(u * p.w), g = v, fork = floor(w * 3.0f) - 1.0f;
        float3 here = crack(vein, g, fork, p, q, c.numbers0.x);
        s.position = c.origin + kiln_rotate(c.rotation, here * c.scale);
        s.velocity = kiln_rotate(c.rotation, normalize(crack(vein, g + 0.02f, fork, p, q, c.numbers0.x) - here) * c.scale);
        return;
    } else if (p.x < 12.5f) {
        // SKY: the light runs out along the clouds. speed, reach, height | depth, waviness, stretch
        r = 9.0f + front(age, p.y, p.z) * (1.0f - q.x * w * w);
        y = p.w + q.y * sin(5.0f * a + 2.0f * age) + (w - 0.5f) * 5.0f;
        tangent = v < 0.5f ? float3(-sin(a), 0, cos(a)) : float3(cos(a), 0, sin(a));
    } else if (p.x < 13.5f) {
        // ASH: radius, height, fall speed | sway
        r = p.y * sqrt(v);
        y = p.z * (0.15f + 0.85f * w) - p.w * age * (0.6f + 0.8f * frac(u * 77.7f));
        a += 0.05f * age;
        float2 sway = q.x * float2(sin(age * 1.3f + 50.0f * u), cos(age * 1.1f + 90.0f * v));
        s.position = c.origin + kiln_rotate(c.rotation, float3(r * cos(a) + sway.x, max(y, 0.2f), r * sin(a) + sway.y) * c.scale);
        s.velocity = float3(0.35f * sway.y, -p.w, -0.35f * sway.x);
        return;
    } else if (p.x > 14.5f) {
        // BOLTS: ring radius, rise and start height of the cap | its tube, bolts, strikes a second of each
        float b = floor(u * q.y);
        float2 id = float2(b, floor(age * q.z + b * 0.618f));
        float3 here = bolt(v, id, p, q, age);
        s.position = c.origin + kiln_rotate(c.rotation, here * c.scale);
        s.velocity = kiln_rotate(c.rotation, (bolt(v + 0.02f, id, p, q, age) - here) * c.scale);
        return;
    } else {
        // PILLAR of light: radius, height | climb
        float f = frac(v + age * q.x);
        r = p.y * (w - 0.5f) * (1.0f - 0.8f * t);
        y = p.z * f;
        tangent = float3(0, 1, 0);
    }
    float3 local = float3(r * cos(a), y, r * sin(a));
    s.position = c.origin + kiln_rotate(c.rotation, local * c.scale);
    s.velocity = kiln_rotate(c.rotation, tangent * c.scale);
}

void shape(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float4 p = c.user0, q = c.user1;
    float mode = p.x, u = s.aux, v = frac(u * 127.63f), w = frac(u * 2309.43f), age = s.age;
    if (mode == 5.0f) {
        l.scale *= 0.75f + 0.5f * v;
        l.roll = (u - 0.5f) * 1.6f + (v - 0.5f) * age * 0.5f;
        l.color *= 0.75f + 0.5f * v;
    } else if (mode == 6.0f || mode == 7.0f) {
        l.scale *= 0.7f + 0.6f * w;
        l.roll = TAU * v + (u - 0.5f) * age * 0.35f;
        if (mode == 7.0f) { float f = frac(v * 0.9f + age * p.w); l.alpha *= saturate(10.0f * min(f + 0.02f, 1.0f - f)) * (1.0f - 0.9f * gone(q, age)); }
        if (q.w > 0.0f) {
            // Soot outside, furnace inside: the outer billows go dark and the light comes out between them.
            float skin = soft((w - 0.2f) / 0.6f) * saturate(age * 1.4f);
            l.color *= lerp(1.0f + 0.8f * exp(-0.6f * age), 0.10f + 0.16f * u, skin * q.w);
        } else if (q.w < 0.0f) {
            // Smoke over a furnace: its underside glows until the ground cools.
            float h = (s.position.y - c.origin.y) / (c.scale * (q.y + p.z + 6.0f));
            l.color += float3(1.0f, 0.30f, 0.07f) * 0.55f * exp(-5.0f * saturate(h)) * exp(-0.22f * age);
        }
    } else if (mode == 8.0f) {
        l.scale.x *= 0.5f + 0.8f * v;
        l.scale.y = l.scale.x + 0.045f * length(s.velocity);
    } else if (mode == 9.0f) {
        float flight = Flies + Longer * min(16.0f, floor(u * 17.0f));
        float at = age - p.y * w * w;
        l.alpha *= saturate(at * 9.0f) * saturate((flight - at) * 5.0f);
        if (at >= flight) l.visible = false;
        l.scale *= 0.67f + 0.53f * v;
        if (q.x > 0.0f) {
            // the flame behind a stone: a bright point that opens into dark smoke
            l.scale *= 0.35f + 1.15f * w;
            l.alpha *= 1.0f - 0.8f * w;
            l.color *= lerp(2.4f, 0.12f, sqrt(w));
        }
        l.roll += TAU * u + (v - 0.5f) * age;
    } else if (mode == 10.0f || mode == 4.0f) {
        l.scale *= 0.67f + 0.53f * v;
        l.roll += TAU * u + (v - 0.5f) * age;
        if (mode == 4.0f && q.w > 0.0f) {
            // The ball goes out unevenly: some of it is soot already while a few hearts of it still glow orange.
            float k = frac(u * 911.71f), late = soft((age - 0.85f) / 0.7f);
            l.color *= k < 0.36f ? lerp(1.0f, 0.07f, late) : k > 0.78f ? lerp(1.0f, float3(2.4f, 3.4f, 2.0f), late) : 1.0f;
        }
    } else if (mode == 11.0f) {
        // the veins fill from the middle, then breathe and cool from the rim inward
        float hot = saturate((age - v * 0.55f) * 6.0f) * saturate(1.0f - (age - 2.6f * (1.6f - v)) * 0.17f);
        l.alpha *= hot;
        l.color *= 0.65f + 0.35f * sin(age * 2.3f + 9.0f * v + 20.0f * floor(u * p.w)) + 2.0f * exp(-3.0f * max(age - v * 0.55f, 0.0f));
        l.scale.x *= (1.35f - v) * (w < 0.34f ? 1.3f : 0.7f);
        l.scale.y = p.y * 0.05f;
    } else if (mode == 12.0f) {
        l.scale.y = l.scale.x * (1.0f + q.z * (v < 0.5f ? 8.0f : 15.0f));
        l.scale.x *= 0.5f + w;
    } else if (mode == 13.0f) {
        l.scale *= 0.5f + 0.9f * w;
        l.color *= 0.6f + 0.4f * sin(age * (3.0f + 6.0f * v) + 60.0f * u);
        l.roll += age * (v - 0.5f) * 4.0f;
    } else if (mode == 15.0f) {
        float beat = age * q.z + floor(u * q.y) * 0.618f, since = frac(beat) / q.z;
        float lit = exp(-5.0f * since) * (0.55f + 0.45f * sin(since * 95.0f)) * saturate(age - 0.9f);
        l.visible = lit > 0.02f;
        l.alpha *= lit;
        if (w < 0.10f) { l.scale *= 22.0f; l.alpha *= 0.05f; }
        else { l.scale.x *= 0.6f; l.scale.y = 1.5f; }
    } else if (mode == 14.0f) {
        l.scale.y = l.scale.x * 7.0f;
        l.scale.x *= 1.0f - 0.75f * c.t;
    }
}

#define KILN_SPAWN seed
#define KILN_UPDATE travel
#define KILN_DRAW shape
#include "kiln_hooks_main.hlsl"
