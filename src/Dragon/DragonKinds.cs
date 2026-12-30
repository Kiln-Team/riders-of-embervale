// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One of the dragon's sounds: a cue of art/sound/cues.py.</summary>
/// <param name="Reach">Metres at which the game lets it end.</param>
internal sealed record DragonCue(string Cue, double Reach)
{
    private SoundId? _id;
    internal SoundId Id => _id ??= SoundId.Named(HorseKinds.ModId, Cue);
}

/// <summary>What the wild dragons are made of: the names of their files, and which sounds they make.</summary>
internal static class DragonKinds
{
    internal static string CreatureOf(string name) => $"dragon-{name}";
    /// <summary>Kiln's note on each of these bodies, so that a server can find them.</summary>
    internal const string Tag = "kiln-warhorse.dragon";

    /// <summary>The numbers its graph takes from the code, by their names in blocks/dragon.animations.json. A creature's graph has room for about four besides the game's own; each creature has its own room,
    /// so these take none from a horse. The last lays the spikes down where a rider sits: a wild one never asks for it.</summary>
    internal static readonly IReadOnlyList<string> Numbers = ["turn", "climb", "look", "ridden"];

    // ---- blocks/dragon.vfx.json and blocks/dragon.json
    internal const string Draws = "dragon-draws", Maw = "dragon-maw", Bursts = "dragon-bursts", Coughs = "dragon-coughs",
        Flames = "dragon-flames", Crash = "dragon-crash", Dust = "dragon-dust", Sweep = "dragon-sweep", Gust = "dragon-gust", Roars = "dragon-roars",
        Hit = "dragon-hit", Glances = "dragon-glances", Ropes = "dragon-ropes", Slap = "dragon-slap",
        Strike = "dragon-strike", Blast = "dragon-blast", Trail = "dragon-trail", Trench = "dragon-trench", Scar = "dragon-scar", GroundLight = "dragon-ground-light", BurntEdge = "dragon-burnt-edge", Breaks = "dragon-breaks", Steam = "dragon-steam",
        // Fire her rider holds back: between her jaws, and on her throat (DragonCharge).
        Charge = "dragon-charge", Neck = "dragon-throat",
        // A tree goes down: her body goes through it, or it burns.
        Fells = "dragon-fells", Torch = "dragon-torch";
    // The second fight (out/dragon/fight2/LOOKS.md): signs in the ground, craters in three sizes, wing and tail, fire and pitch, rage.
    internal const string Gathers = "dragon-gathers", Cracks = "dragon-cracks", Embers = "dragon-embers",
        Crater3 = "dragon-crater-3", Crater5 = "dragon-crater-5", Ring = "dragon-ring", Swipe = "dragon-swipe",
        Scrapes = "dragon-scrapes", Lash = "dragon-lash", Thuds = "dragon-thuds",
        // Her gust at a player has dust of its own: it is gone before her next blow.
        GustWind = "dragon-gust-wind", GustSweep = "dragon-gust-sweep", GustThuds = "dragon-gust-thuds",
        Seethes = "dragon-seethes", Erupts = "dragon-erupts", Belly = "dragon-belly", Gob = "dragon-gob", GobLeaves = "dragon-gob-leaves", GobErupts = "dragon-gob-erupts", Spat = "dragon-spat",
        Burns = "dragon-burns", Smoulders = "dragon-smoulders",
        Rages = "dragon-rages", RagesWithin = "dragon-rages-within", Steps = "dragon-steps", StepsRage = "dragon-steps-rage";
    // Her dive (DiveSeen; shaders/dive.hlsl): she kindles and burns, what she leaves in the sky, her light, the sky's red on her, and the light by which one sees her in the shot by day; the sign on the ground and the way to it at the edge of the picture.
    internal const string DiveFire = "dragon-dive-fire", DiveStreak = "dragon-dive-streak", DiveLight = "dragon-dive-light", DiveKindles = "dragon-dive-kindles", DiveLicks = "dragon-dive-licks", DiveRim = "dragon-dive-rim", DiveLamp = "dragon-dive-lamp", DiveSign = "dragon-dive-sign", DiveEdge = "dragon-dive-edge",
        // Its blow (shaders/blast.hlsl; the flash and the ball of fire are RageWhite and RageBall): the front of dust, stones, the cloud, and what smoulders in the crater.
        DiveFront = "dragon-dive-front", DiveStones = "dragon-dive-stones", DiveCloud = "dragon-dive-cloud", DiveEmbers = "dragon-dive-embers";
    // Her last charge (ChargeSeen; shaders/rage.hlsl on her, shaders/scorch.hlsl round her): the fire in her breast, the light that runs out from it under her skin along neck, back, tail, arms, hands and fingers, embers off her, her breath, what is drawn into her, the ground round her and the air over it that goes
    // in to her, the clouds over her, the blast of her roar, the launch with its flash, the second stroke, and the pillar of fire under her. Then what the dive has of its own: the comet, its head, its light on the ground; and of the blow the white and the ball of fire.
    internal const string RageHeart = "dragon-rage-heart", RageNeck = "dragon-rage-neck", RageBack = "dragon-rage-back", RageTail = "dragon-rage-tail", RageArm = "dragon-rage-arm", RageHand = "dragon-rage-hand", RageFinger = "dragon-rage-finger", RageEmbers = "dragon-rage-embers", RageBreath = "dragon-rage-breath",
        RageGathers = "dragon-rage-gathers", RageGround = "dragon-rage-ground", RageInwards = "dragon-rage-inwards", RageClouds = "dragon-rage-clouds", RageBlast = "dragon-rage-blast", RageLaunch = "dragon-rage-launch", RageFlash = "dragon-rage-flash", RageSecond = "dragon-rage-second", RagePillar = "dragon-rage-pillar",
        RageComet = "dragon-rage-comet", RageHead = "dragon-rage-head", RageShine = "dragon-rage-shine", RageWhite = "dragon-rage-white", RageBall = "dragon-rage-ball";
    // The burning rocks (shaders/meteor.hlsl), large and small; and how she climbs out of her crater.
    internal const string RockFalls = "dragon-falls", Rock = "dragon-rock", RockSmall = "dragon-rock-small",
        RockBursts = "dragon-rock-bursts", RockBurns = "dragon-rock-burns", Heaves = "dragon-heaves", BreaksOut = "dragon-breaks-out";
    // The last act (shaders/finale.hlsl): the sky, what drifts down out of it, its light; and its meteors, near and far. What one that strikes leaves burning is a rock's of her dive.
    internal const string RedSky = "dragon-red-sky", RedAir = "dragon-red-air", RedLight = "dragon-red-light", RedEdge = "dragon-red-edge",
        MeteorFalls = "dragon-meteor-falls", MeteorSign = "dragon-meteor-sign", MeteorStrikes = "dragon-meteor-strikes", MeteorOut = "dragon-meteor-out", MeteorFar = "dragon-meteor-far";
    // Her end by the hand of a player (FinishSeen; shaders/finish.hlsl): the fire between her jaws, how it bursts out at the blow and where the spear went in, the spark that runs back to her throat, her breath over the ground, what lies burning before her jaws, dust and embers as her wings fall, the last smoke, and the light of the film at night.
    internal const string FinishJaws = "dragon-finish-jaws", FinishBursts = "dragon-finish-bursts", FinishCracks = "dragon-finish-cracks", FinishRuns = "dragon-finish-runs", FinishBreath = "dragon-finish-breath", FinishFalls = "dragon-finish-falls", FinishEmbers = "dragon-finish-embers",
        FinishSmoke = "dragon-finish-smoke", FinishLamp = "dragon-finish-lamp";
    /// <summary>Fire on the ground that looks otherwise before a bright sky, and the name of that look (blocks/dragon.vfx.json).</summary>
    internal static readonly IReadOnlyList<string> ByDay = [Trail, Trench, Scar, Flames, Belly, RockBurns, Burns];
    internal static string Day(string look) => look + "-day";
    // Her storm (Storm; shaders/storm.hlsl, shaders/gust.hlsl): the ring of fire, by night and by day, and what licks out of it, its light; a beat's front and what it tears along; the wind round the picture, past its edges, and the air she draws in.
    internal const string StormRing = "dragon-storm-ring", StormRingDay = "dragon-storm-ring-day", StormLicks = "dragon-storm-licks", StormLight = "dragon-storm-light", StormGust = "dragon-storm-gust", StormTorn = "dragon-storm-torn",
        StormBlows = "dragon-storm-wind", StormRush = "dragon-storm-rush", StormDrawn = "dragon-storm-drawn";
    /// <summary>What is played only while she storms, by whoever is there: the wind's two layers, the ring, the beat, and the ring as it lights up (art/sound/cues.py).</summary>
    internal const string StormWind = "storm-wind", StormHowl = "storm-howl", StormFire = "storm-fire", StormBeat = "storm-beat", StormLights = "storm-lights";
    internal static readonly IReadOnlyList<string> Effects = [.. ByDay.Select(Day), Draws, Maw, Bursts, Coughs, Flames, Crash, Dust, Sweep, Gust, Roars, Hit, Glances, Ropes, Slap, Fells, Torch, Strike, Blast, Trail, Trench, Scar, GroundLight, BurntEdge, Breaks, Steam, Charge, Neck,
        Gathers, Cracks, Embers, Crater3, Crater5, Ring, Swipe, Scrapes, Lash, Thuds, GustWind, GustSweep, GustThuds, Seethes, Erupts, Belly, Gob, Spat, Burns, Smoulders, Rages, RagesWithin, Steps, StepsRage,
        DiveFire, DiveStreak, DiveLight, DiveKindles, DiveLicks, DiveRim, DiveLamp, DiveSign, DiveEdge, DiveFront, DiveStones, DiveCloud, DiveEmbers,
        RageHeart, RageNeck, RageBack, RageTail, RageArm, RageHand, RageFinger, RageEmbers, RageBreath, RageGathers, RageGround, RageInwards, RageClouds, RageBlast, RageLaunch, RageFlash, RageSecond, RagePillar, RageComet, RageHead, RageShine, RageWhite, RageBall, RockFalls, Rock, RockSmall, RockBursts, RockBurns, Heaves, BreaksOut, GobLeaves, GobErupts, StormRing, StormRingDay, StormLicks, StormLight, StormGust, StormTorn, StormBlows, StormRush, StormDrawn,
        RedSky, RedAir, RedLight, RedEdge, MeteorFalls, MeteorSign, MeteorStrikes, MeteorOut, MeteorFar, FinishJaws, FinishBursts, FinishCracks, FinishRuns, FinishBreath, FinishFalls, FinishEmbers, FinishSmoke, FinishLamp, .. NightStars.Effects];
    /// <summary>The fire out of her mouth is the breath of the game's own dragon in the colours of fire: as large as she is, and it takes no room of ours for its pictures.</summary>
    internal static readonly VfxId Fire = VfxId.Of(new Guid("129ddc47-de2b-485d-88fb-79a861718878"));
    /// <summary>Two small effects of the game's that paint one picture on the ground: ours to change, for nothing in the game uses them (blocks/dragon-burnt.json).</summary>
    internal static readonly VfxId BurntGround = VfxId.Of(new Guid("2940b593-3dfe-4865-83ca-6b115a77c7e2")), BurntCracks = VfxId.Of(new Guid("1a87c550-eb3a-4ba6-b2e6-387792b69a52"));
    /// <summary>Where the fire begins, deep in her open mouth: the joint "mouth_fire" (blocks/dragon.bodies.json).</summary>
    internal static readonly Slot MouthSlot = Slot.Generic01;
    /// <summary>The upper end of her throat, the joint "neck_011". An effect there is turned as the joint is: its up is up, minus x runs on to her head.</summary>
    internal static readonly Slot NeckSlot = Slot.Generic02;
    /// <summary>From there to the middle between her jaws when they are wide open, metres in the joint's own axes at the size she is made as: 0.23 at full size (art/dragon/aim.py; out/dragon/FIRE.md).
    /// The game mirrors x, so that is the way of her fire backwards: more of it begins deeper in her throat.</summary>
    internal static readonly Vector3 Throat = new Vector3(0, -0.23f, 0) * DragonNumbers.MadeAt;
    internal const string Loot = "dragon-loot";
    /// <summary>The ground burns in so many pieces, each from the moment the jet reaches it.</summary>
    internal const int Pieces = 6;

    // ---- art/sound/cues.py: how loud each of them is stands there
    internal static readonly DragonCue
        Roar = new("dragon-roar", 150), Tips = new("dragon-tips", 150), Passes = new("dragon-passes", 150), Beat = new("dragon-beat", 150), Pain = new("dragon-pain", 150), Growl = new("dragon-growl", 150),
        Lights = new("dragon-fire-start", 150), Breath = new("dragon-fire", 150), GoesOut = new("dragon-fire-end", 150), Burst = new("dragon-burst", 75), Grass = new("dragon-grass", 45),
        Dies = new("dragon-dies", 150), Lands = new("dragon-lands", 100),
        // At her roost only. Her shared standing clip must stay silent in a fight and under a rider.
        RoostNose = new("dragon-roost-nose", 27), RoostMurmur = new("dragon-roost-murmur", 27),
        // Where the fire of a tamed one comes down (FireHeard).
        Blow = new("dragon-blow", 200), Falls = new("dragon-wall", 200), Crackle = new("dragon-crackle", 70),
        // What the ground and the water give back of her wind as she flies low (OwnWash).
        LowGround = new("dragon-low-ground", 110), LowWater = new("dragon-low-water", 110),
        // Her fight on the ground: she draws back for a quick blow, or draws herself up for a heavy one; what she has spat bursts; her wing or her tail strikes this player; whoever she has thrown
        // comes down; and the skin of her wings, close by. What a blow says by itself, whoever is where, is in her clips (art/sound/animals.py, HERS).
        Snarls = new("dragon-snarl", 110), DrawsUp = new("dragon-draws", 130), SpatBursts = new("dragon-spat", 120), SpatFar = new("dragon-spat-far", 120), Slaps = new("dragon-slap", 90), ComesDown = new("dragon-thrown", 55), Flexes = new("dragon-beat-skin", 45),
        // The last act (RedSky): the hum of the burning sky, in the player's ears; a meteor on its way, its blow and the stones after it; and thunder from far off.
        SkyHums = new("dragon-sky", 0), MeteorRoars = new("dragon-meteor-air", 200), MeteorBlow = new("dragon-meteor-blow", 200), MeteorStones = new("dragon-meteor-stones", 110), Thunder = new("dragon-thunder", 200);
    internal static readonly IReadOnlyList<DragonCue> Cues = [Roar, Tips, Passes, Beat, Pain, Growl, Lights, Breath, GoesOut, Burst, Grass, Dies, Lands, Blow, Falls, Crackle, LowGround, LowWater,
        Snarls, DrawsUp, SpatBursts, SpatFar, Slaps, ComesDown, Flexes, SkyHums, MeteorRoars, MeteorBlow, MeteorStones, Thunder, RoostNose, RoostMurmur];
    /// <summary>The fire's voice is one breath cut in three: so many seconds after its lighting begins the loop begins too, unheard, and comes up under it in so many more. Until both are through, the
    /// lighting burns on. When it took over at once, in the middle of the voice, every jet knocked there, and with a tone in it.</summary>
    internal const double LightsFor = 0.35, TakesOver = 0.5;

    /// <summary>A sound from high up is played nearer to whoever hears it, on the way to where it comes from: she circles further off than any of them reach.</summary>
    internal static WorldPosition HeardAt(WorldPosition ear, WorldPosition from, DragonCue cue)
    {
        var way = new Vector3((float)(from.X - ear.X), (float)(from.Y - ear.Y), (float)(from.Z - ear.Z));
        var most = (float)(cue.Reach * NearerThan);
        if (way.Length() <= most) return from;
        way *= most / way.Length();
        return new(ear.X + way.X, ear.Y + way.Y, ear.Z + way.Z);
    }

    /// <summary>Of a sound's reach: at the end of it nothing is left to hear.</summary>
    private const double NearerThan = 0.6;
}

/// <summary>What is known of the land and the sky round a player. One look at a time: each is a ray, and all mods share those.</summary>
internal sealed class DragonAround
{
    private static readonly (double Yaw, double Metres)[] s_shroud =
        [(0, 0), .. Enumerable.Range(0, 8).Select(i => (i * 45.0, 55.0)), .. Enumerable.Range(0, 8).Select(i => (i * 45.0 + 22.5, 115.0))];
    /// <summary>Straight up, and four ways aslant.</summary>
    private static readonly Vector3[] s_sky = [Vector3.UnitY, .. Enumerable.Range(0, 4).Select(i => Vector3.Normalize(new Vector3(MathF.Sin(i * MathF.PI / 2), 1.4f, MathF.Cos(i * MathF.PI / 2))))];

    private readonly bool[] _free = new bool[s_sky.Length];
    private int _shroudNext, _skyNext;
    private Flat? _shroud;

    /// <summary>Shroud was found, and it is still near enough to here.</summary>
    internal bool NearShroud(Flat at) => _shroud is { } there && there.To(at) <= DragonNumbers.ShroudWithin;

    /// <summary>The next place to look for shroud at.</summary>
    internal Flat Next(Flat at)
    {
        var (yaw, metres) = s_shroud[_shroudNext++ % s_shroud.Length];
        return metres == 0 ? at : at.Along(yaw, metres);
    }

    internal void Found(Flat shroud) => _shroud = shroud;

    /// <summary>The next way to look into the sky; <see cref="Sky"/> takes the answer.</summary>
    internal Vector3 NextSky => s_sky[_skyNext];
    internal void Sky(bool free)
    {
        _free[_skyNext] = free;
        _skyNext = (_skyNext + 1) % s_sky.Length;
    }

    /// <summary>The share of the sky that is free. Nothing as long as there is something straight above, or nobody has looked.</summary>
    internal double Open => _free[0] ? (double)_free.Count(f => f) / _free.Length : 0;
}
