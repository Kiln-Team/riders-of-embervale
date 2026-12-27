// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Where an effect of a moment stands: upright, with its up turned into the way of the blow, out of her jaws, to her right, where her wing falls,
/// in her own frame (<see cref="FeltLook.Off"/>), or in the air on its way from her mouth to the moment's place.
/// Of a fight look (<see cref="FeltLook.Real"/>) <see cref="Way"/> is upright, its forward the moment's way. <see cref="Slope"/>: its up is the slope's.
/// <see cref="Rock"/>: the rock itself, from its start.</summary>
internal enum FeltFrom : byte { Ground, Way, Jaws, Side, Hers, Flies, Slope, Rock }

/// <summary>Of a look in her own frame that goes with wing or tail: which way it faces and, for a swing, which way round it goes (its number7).
/// <see cref="Drawn"/>: the tail is drawn out to one side. <see cref="Lashes"/>: it comes back through the half circle. <see cref="Lies"/>: where it falls. <see cref="Home"/>: it is dragged back.
/// <see cref="LeftWing"/>, <see cref="RightWing"/>: that wing, whichever way the blow goes; it lies <see cref="FeltLook.Faces"/> degrees off her nose, and round it goes to her tail.</summary>
internal enum FeltRound : byte { None, Wing, Drawn, Lashes, Lies, Home, LeftWing, RightWing }

/// <summary>One effect of a moment.</summary>
/// <param name="Look">Its name in blocks/dragon.vfx.json.</param>
/// <param name="Size">1: as large as it is made.</param>
/// <param name="After">Seconds after the moment is said. Below 0, with <see cref="ToBlow"/>: at once, and it goes on for so long after the blow.</param>
internal readonly record struct FeltLook(string Look, double Size, FeltFrom From = FeltFrom.Ground, double After = 0)
{
    /// <summary>A <see cref="Time"/>: as long as it still is until the blow, the moment's seconds less <see cref="After"/>. Under <see cref="LeastTime"/> the look isn't shown at all.</summary>
    internal const double ToBlow = -1;
    /// <summary>A <see cref="Time"/>: as long as the moment says it goes on.</summary>
    internal const double Goes = -2;
    internal const double LeastTime = 0.5;

    /// <summary>One of the looks of her fight (out/dragon/fight2/LOOKS.md): made as large as they are for her, so it goes by her size alone, not by how hard the blow is.</summary>
    internal bool Real { get; init; }
    /// <summary>Its number0, seconds; NaN: the look's own.</summary>
    internal double Time { get; init; } = double.NaN;
    /// <summary>As large as it is made, whatever her size is: a meteor is none of hers.</summary>
    internal bool Alone { get; init; }
    internal FeltRound Round { get; init; }
    /// <summary>Of one wing: so many degrees off her nose, on that wing's side. <see cref="Off"/> is along it then.</summary>
    internal double Faces { get; init; }
    /// <summary>For <see cref="FeltFrom.Hers"/>: metres from her feet, to the side the blow is on, up and ahead. For what stands on the ground: so far from the place, in the world's axes.</summary>
    internal Vector3 Off { get; init; }
    /// <summary>Only while she rages.</summary>
    internal bool Raging { get; init; }
    /// <summary>Only of a moment that is at least so hard.</summary>
    internal float Least { get; init; }
    /// <summary>So much of its pieces is shown, 0 to 1; and of that on a server that shows less of its effects. A place that will hurt is shown whole on every server, and one that burns with enough flames that nobody takes it for burnt out.</summary>
    internal float Share { get; init; } = 1;
    internal float Less { get; init; } = 1;

    internal static FeltLook Fight(string look, double size = 1, FeltFrom from = FeltFrom.Ground, double after = 0, double time = double.NaN, FeltRound round = FeltRound.None, Vector3 off = default, bool raging = false, float share = 1, float less = 1, double faces = 0) =>
        new(look, size, from, after) { Real = true, Time = time, Round = round, Off = off, Raging = raging, Share = share, Less = less, Faces = faces };
}

/// <summary>How a moment goes through the view of whoever stands near.</summary>
/// <param name="Metres">It moves the view so far at the most, right beside it.</param>
/// <param name="Seconds">Until nothing is left of it.</param>
/// <param name="Full">Up to so many metres away it is felt in full, and from <paramref name="Far"/> on not at all.</param>
/// <param name="Hertz">Heavy things are slow, a voice is quick.</param>
/// <param name="Down">And one push down of so many metres, as it strikes.</param>
/// <param name="After">Seconds after the moment is said.</param>
internal readonly record struct FeltShake(double Metres, double Seconds, double Full, double Far, double Hertz = 9, double Down = 0, double After = 0)
{
    /// <summary>It is in the wall of dust that runs out from her dive: it comes when that is there (<see cref="DiveSeen.FrontAt"/>), and to everybody whom that gets to in full.</summary>
    internal bool Front { get; init; }

    /// <summary>What is left of it so many metres away, 0 to 1.</summary>
    internal double Share(double away)
    {
        var left = Far <= Full ? 0 : Math.Clamp((Far - away) / (Far - Full), 0, 1);
        return left * left;
    }
}

/// <summary>All of one moment.</summary>
internal sealed record Felt(FeltLook[] Looks, params FeltShake[] Shakes);

/// <summary>
/// What of each moment is seen and felt, all of it in one table, to be changed after a look at them in the game. The seconds after a moment are those of her clips
/// (models/dragon-flight.json, "moments"): a body falls limb by limb. The rules say how hard it is (<see cref="DragonSign.Hard"/>): a beat in the air 0.3, what comes to rest 0.4.
/// </summary>
internal static class DragonFeel
{
    /// <summary>Seconds into "dazed_in", as models/dragon-flight.json has them: her left hand catches her once more, her breast, her head, and at last her right wing slaps down.</summary>
    internal const double HandFalls = 0.46, BreastFalls = 1.30, HeadFalls = 1.62, WingFalls = 1.68;
    /// <summary>Seconds from the net on her back to her breast on the ground, in "net_falls".</summary>
    internal const double NetFells = 0.34;

    private static readonly Dictionary<(DragonDoes, DragonPhase), Felt> s_all = new()
    {
        // ---- blows: where they come down
        [(DragonDoes.Bite, DragonPhase.Now)] = new([new(DragonKinds.Dust, 0.35)], new FeltShake(0.06, 0.35, 5, 24, 11)),
        [(DragonDoes.Snap, DragonPhase.Now)] = new([new(DragonKinds.Dust, 0.4)], new FeltShake(0.07, 0.35, 5, 26, 11)),
        [(DragonDoes.Lunge, DragonPhase.Now)] = new([new(DragonKinds.Crash, 0.5), new(DragonKinds.Sweep, 0.7, FeltFrom.Way)], new FeltShake(0.32, 0.6, 7, 48, Down: 0.16)),
        [(DragonDoes.WingLeft, DragonPhase.Now)] = new([new(DragonKinds.Sweep, 1, FeltFrom.Way), new(DragonKinds.Crash, 0.35)], new FeltShake(0.28, 0.55, 8, 46, Down: 0.12)),
        [(DragonDoes.WingRight, DragonPhase.Now)] = new([new(DragonKinds.Sweep, 1, FeltFrom.Way), new(DragonKinds.Crash, 0.35)], new FeltShake(0.28, 0.55, 8, 46, Down: 0.12)),
        // Flat on the ground under the net, a moment after it has begun to hurt.
        [(DragonDoes.Tail, DragonPhase.Now)] = new([new(DragonKinds.Sweep, 1.15, FeltFrom.Way, After: HuntClips.TailFalls), new(DragonKinds.Crash, 0.4, After: HuntClips.TailFalls)], new FeltShake(0.32, 0.6, 8, 50, Down: 0.14, After: HuntClips.TailFalls)),
        [(DragonDoes.Drop, DragonPhase.Now)] = new([FeltLook.Fight(DragonKinds.Crater5), FeltLook.Fight(DragonKinds.Smoulders, 1.7)], new FeltShake(0.44, 0.8, 9, 65, Down: 0.36)),
        // One beat and she is off: the wind of it where she stood. Then all of her comes down.
        [(DragonDoes.Leap, DragonPhase.Now)] = new([new(DragonKinds.Crash, 0.45), new(DragonKinds.Gust, 1.15, After: 0.24)], new FeltShake(0.09, 0.6, 8, 48)),
        [(DragonDoes.Leap, DragonPhase.Over)] = new([FeltLook.Fight(DragonKinds.Crater5), FeltLook.Fight(DragonKinds.Smoulders, 1.7), new(DragonKinds.Gust, 1.3)], new FeltShake(0.6, 1.1, 12, 90, Down: 0.48)),

        // ---- her weight
        [(DragonDoes.Lands, DragonPhase.Now)] = new([new(DragonKinds.Crash, 0.8), new(DragonKinds.Gust, 1.1)], new FeltShake(0.2, 0.9, 10, 75, Down: 0.14)),
        [(DragonDoes.TakesOff, DragonPhase.Now)] = new([new(DragonKinds.Gust, 1.3), new(DragonKinds.Crash, 0.4)], new FeltShake(0.1, 0.7, 9, 55)),
        [(DragonDoes.Crashes, DragonPhase.Now)] = new([new(DragonKinds.Crash, 1.35), new(DragonKinds.Gust, 1.4)], new FeltShake(0.68, 1.3, 14, 120, 8, 0.56)),
        [(DragonDoes.Settles, DragonPhase.Now)] = new([new(DragonKinds.Dust, 1.5)], new FeltShake(0.14, 0.45, 8, 42)),
        [(DragonDoes.Beats, DragonPhase.Now)] = new([new(DragonKinds.Gust, 1.7)], new FeltShake(0.11, 0.5, 8, 34, 7)),
        [(DragonDoes.Roars, DragonPhase.Now)] = new([new(DragonKinds.Roars, 1, FeltFrom.Jaws)], new FeltShake(0.055, 1.7, 14, 85, 15)),
        [(DragonDoes.Staggers, DragonPhase.Now)] = new([new(DragonKinds.Dust, 0.8), new(DragonKinds.Crash, 0.3)], new FeltShake(0.07, 0.45, 8, 40)),
        // She sinks: her hand, her breast (the heaviest of all), her head, her wing. Her death has nothing here: whatever of her strikes the ground then is said as it does (Crashes, Settles).
        [(DragonDoes.Dazed, DragonPhase.Sign)] = new([new(DragonKinds.Crash, 0.35, After: HandFalls), new(DragonKinds.Crash, 1.05, After: BreastFalls), new(DragonKinds.Dust, 0.8, After: HeadFalls), new(DragonKinds.Slap, 1, FeltFrom.Side, WingFalls)],
            new(0.09, 0.45, 8, 48, After: HandFalls), new(0.3, 1.1, 12, 90, Down: 0.24, After: BreastFalls), new(0.15, 0.6, 9, 60, Down: 0.05, After: HeadFalls)),

        // ---- the net. What it throws up itself begins with its clips (TrapMoves, NetLooks); of the ropes that give only those on her right, for her left side of it goes all at once.
        [(DragonDoes.NetFalls, DragonPhase.Now)] = new([], new FeltShake(0.04, 0.4, 8, 36)),
        // It strikes her, and it fells her: her breast comes down as hard as when she is beaten. And as hard once more as she tears loose.
        [(DragonDoes.NetOnHer, DragonPhase.Now)] = new([], new(0.12, 0.6, 9, 55, Down: 0.06), new(0.3, 1.1, 12, 90, Down: 0.24, After: NetFells)),
        [(DragonDoes.NetTears, DragonPhase.Now)] = new([new(DragonKinds.Ropes, 0.6) { Least = 0.5f }], new FeltShake(0.06, 0.4, 8, 40)),
        [(DragonDoes.NetBursts, DragonPhase.Now)] = new([], new FeltShake(0.3, 1.1, 12, 90, Down: 0.24)),

        // ---- the second fight. Sizes, places and seconds of its looks are FX's (out/dragon/fight2/LOOKS.md); what has none of its own yet shows the old ones.
        // Dust runs to the wing as it opens, at that shoulder. It flies up right behind the wing's edge, and it still stands there when the wing goes home: that has no trail of its own.
        [(DragonDoes.Swipe, DragonPhase.Sign)] = new([FeltLook.Fight(DragonKinds.Gathers, 0.7, FeltFrom.Hers, time: FeltLook.ToBlow, off: new(2.2f, 0, 2.5f))]),
        [(DragonDoes.Swipe, DragonPhase.Now)] = new([FeltLook.Fight(DragonKinds.Swipe, 1, FeltFrom.Hers, after: 0.03, time: 0.42, round: FeltRound.Wing)], new FeltShake(0.44, 0.9, 10, 60, Down: 0.26)),
        // Seconds into her lash: the tail is drawn out from .4, lashes at 1.2, falls at 1.78 and is dragged home from 1.9. One that goes straight back has no time to be drawn out.
        [(DragonDoes.Lash, DragonPhase.Sign)] = new([FeltLook.Fight(DragonKinds.Scrapes, 1, FeltFrom.Hers, after: 0.4, time: FeltLook.ToBlow, round: FeltRound.Drawn)]),
        [(DragonDoes.Lash, DragonPhase.Now)] = new([FeltLook.Fight(DragonKinds.Lash, 1, FeltFrom.Hers, time: 0.5, round: FeltRound.Lashes),
            FeltLook.Fight(DragonKinds.Steps, 1.3, FeltFrom.Hers, after: 0.08),
            FeltLook.Fight(DragonKinds.Thuds, 1, FeltFrom.Hers, after: 0.58, round: FeltRound.Lies, off: new(0, 0, 6.5f)),
            FeltLook.Fight(DragonKinds.Scrapes, 1, FeltFrom.Hers, after: 0.7, time: 1.1, round: FeltRound.Home)], new FeltShake(0.46, 1.0, 10, 60, Down: 0.26)),
        // She rears, and the ground cracks where her hands will come down. The smaller slams that come out of the first tell it by their time alone.
        [(DragonDoes.Slam, DragonPhase.Sign)] = new([FeltLook.Fight(DragonKinds.Gathers, after: 0.22, time: FeltLook.ToBlow), FeltLook.Fight(DragonKinds.Cracks, after: 0.22, time: FeltLook.ToBlow)]),
        [(DragonDoes.Slam, DragonPhase.Now)] = new([FeltLook.Fight(DragonKinds.Crater5), FeltLook.Fight(DragonKinds.Ring), FeltLook.Fight(DragonKinds.Smoulders, 1.7)], new FeltShake(0.66, 1.2, 12, 90, 8, 0.52)),
        [(DragonDoes.Kick, DragonPhase.Now)] = new([FeltLook.Fight(DragonKinds.Crater3), FeltLook.Fight(DragonKinds.Smoulders, raging: true)], new FeltShake(0.24, 0.55, 8, 40, Down: 0.14)),
        [(DragonDoes.Claw, DragonPhase.Now)] = new([new(DragonKinds.Crash, 0.4), new(DragonKinds.Sweep, 0.7, FeltFrom.Way)], new FeltShake(0.2, 0.45, 7, 36, 10, 0.1)),
        // Its fire has a way of its own (FireCloud); this is the wind that runs ahead of it.
        [(DragonDoes.Belly, DragonPhase.Now)] = new([new(DragonKinds.Gust, 0.8)], new FeltShake(0.2, 1.2, 10, 55, 13, 0.08)),
        // Along the trench: it glows brighter and brighter, and bursts.
        [(DragonDoes.Erupts, DragonPhase.Sign)] = new([FeltLook.Fight(DragonKinds.Seethes, from: FeltFrom.Way, time: FeltLook.ToBlow)]),
        [(DragonDoes.Erupts, DragonPhase.Now)] = new([FeltLook.Fight(DragonKinds.Erupts, from: FeltFrom.Way), FeltLook.Fight(DragonKinds.Burns, 0.8, time: 4, less: Simpler)], new FeltShake(0.34, 0.8, 10, 65, Down: 0.2)),
        // Along a strip she will burn from the air.
        [(DragonDoes.Cracks, DragonPhase.Sign)] = new([FeltLook.Fight(DragonKinds.Cracks, 0.8, from: FeltFrom.Way, time: FeltLook.ToBlow)]),
        // Embers where it will come down, and the gob itself on its way there.
        [(DragonDoes.Spit, DragonPhase.Sign)] = new([FeltLook.Fight(DragonKinds.Embers, time: FeltLook.ToBlow), FeltLook.Fight(DragonKinds.Gob, from: FeltFrom.Flies)]),
        [(DragonDoes.Spit, DragonPhase.Now)] = new([FeltLook.Fight(DragonKinds.Spat), FeltLook.Fight(DragonKinds.Crater3), FeltLook.Fight(DragonKinds.Burns, time: FeltLook.Goes, less: Simpler)], new FeltShake(0.18, 0.55, 8, 46, Down: 0.06)),
        // Her dive goes by a course of its own (DiveSeen): what is seen of it, and its sounds. Here is only what goes through the view.
        [(DragonDoes.Bomb, DragonPhase.Sign)] = new([]),
        [(DragonDoes.Bomb, DragonPhase.Now)] = new([],
            // As Orbital Strike of More Spells: hardly anything at first, and then the wall of dust is there.
            new(0.05, 0.6, DiveShow.Near, DiveShow.None, 24), new(0.42, 1.7, DiveShow.Near, DiveShow.None, 9.5) { Front = true }),
        [(DragonDoes.Rock, DragonPhase.Sign)] = new([FeltLook.Fight(DragonKinds.RockFalls, from: FeltFrom.Slope, time: FeltLook.ToBlow), FeltLook.Fight(DragonKinds.Rock, from: FeltFrom.Rock)]),
        [(DragonDoes.Rock, DragonPhase.Now)] = new([FeltLook.Fight(DragonKinds.RockBursts, from: FeltFrom.Slope, less: 0.7f), FeltLook.Fight(DragonKinds.RockBurns, from: FeltFrom.Slope, time: FeltLook.Goes, less: Simpler)],
            new FeltShake(0.2, 0.5, 6, 45, 10, 0.08)),
        // She springs, and the ground bursts under her. How she charges herself up, her trail and the rest of it aren't here.
        [(DragonDoes.Charges, DragonPhase.Now)] = new([FeltLook.Fight(DragonKinds.Crater5, after: RageCourse.Leaves), FeltLook.Fight(DragonKinds.Smoulders, 1.7, after: RageCourse.Leaves), new(DragonKinds.Gust, 1.7, After: RageCourse.Leaves)], new FeltShake(0.6, 1.1, 14, 90, Down: 0.48, After: RageCourse.Leaves)),
        // A meteor of the last act. All of it is made as wide as it hurts (HuntFinale.Rim), whatever her size is. What one hears of it, and the sky it comes out of: RedSky.
        [(DragonDoes.Meteor, DragonPhase.Sign)] = new([FeltLook.Fight(DragonKinds.MeteorSign, from: FeltFrom.Slope, time: FeltLook.ToBlow) with { Alone = true }, FeltLook.Fight(DragonKinds.MeteorFalls, from: FeltFrom.Rock) with { Alone = true }]),
        [(DragonDoes.Meteor, DragonPhase.Now)] = new([FeltLook.Fight(DragonKinds.MeteorStrikes, from: FeltFrom.Slope, less: 0.6f) with { Alone = true }, FeltLook.Fight(DragonKinds.RockBurns, HuntFinale.Burns / 2.5, FeltFrom.Slope, time: FeltLook.Goes, less: Simpler) with { Alone = true }],
            new FeltShake(0.3, 0.8, 6, 60, 9, 0.16)),
        // Seconds into "bomb_out" (out/dragon/fight2/CLIPS.md): the rim trembles and glows, at .9 up she comes, at 1.27 her wings strike down, at 1.40 her hands slam.
        [(DragonDoes.Climbs, DragonPhase.Sign)] = new([FeltLook.Fight(DragonKinds.Heaves, from: FeltFrom.Way, time: 0.9), FeltLook.Fight(DragonKinds.BreaksOut, from: FeltFrom.Way, after: 0.9, less: 0.6f), FeltLook.Fight(DragonKinds.Gust, 1.4, after: 1.27, less: 0.5f)],
            new(0.05, 0.9, 10, 45, 6), new(0.3, 0.8, 10, 60, Down: 0.1, After: 0.9)),
        [(DragonDoes.Climbs, DragonPhase.Now)] = new([FeltLook.Fight(DragonKinds.Ring, 0.7, share: 0.5f, less: 0.6f)], new FeltShake(0.5, 1.0, 12, 90, Down: 0.4)),
        // The wind; .36 s after it both wings lie on the ground, 58 degrees off her nose, and from .68 on they are dragged home, round behind her. Whoever stands there sees her again after .7 s.
        [(DragonDoes.Gust, DragonPhase.Now)] = new([new(DragonKinds.GustWind, 1.4), new(DragonKinds.GustSweep, 1, FeltFrom.Way), 
            FeltLook.Fight(DragonKinds.GustThuds, 1.6, FeltFrom.Hers, after: 0.36, round: FeltRound.LeftWing, off: new(0, 0, 10), faces: 58), FeltLook.Fight(DragonKinds.GustThuds, 1.6, FeltFrom.Hers, after: 0.36, round: FeltRound.RightWing, off: new(0, 0, 10), faces: 58),
            FeltLook.Fight(DragonKinds.Scrapes, 1.1, FeltFrom.Hers, after: 0.68, time: 0.4, round: FeltRound.LeftWing, less: 0.5f, faces: 60), FeltLook.Fight(DragonKinds.Scrapes, 1.1, FeltFrom.Hers, after: 0.68, time: 0.4, round: FeltRound.RightWing, less: 0.5f, faces: 60)], new FeltShake(0.2, 1.1, 10, 55, 6)),
        // The ground glows round the feet of whoever she stalks, until her jaws shut there.
        [(DragonDoes.RageBite, DragonPhase.Sign)] = new([FeltLook.Fight(DragonKinds.Embers, 0.7, time: FeltLook.ToBlow)]),
        [(DragonDoes.RageBite, DragonPhase.Now)] = new([new(DragonKinds.Crash, 0.5), new(DragonKinds.Sweep, 0.8, FeltFrom.Way)], new FeltShake(0.34, 0.65, 7, 48, Down: 0.18)),
        // She hangs over them, and all that is seen, heard and felt of it goes by its own course (Storm). As the ring lights up out there the ground trembles.
        [(DragonDoes.Storm, DragonPhase.Sign)] = new([], new FeltShake(0.05, 1.8, 40, 110, 9)),
        [(DragonDoes.Storm, DragonPhase.Now)] = new([]),
        // A low tremble under one who walks, near her only. Feet that come down together are felt once (DragonFeels).
        [(DragonDoes.Steps, DragonPhase.Now)] = new([FeltLook.Fight(DragonKinds.Steps)], new FeltShake(0.042, 0.35, 8, 25, 5)),
        [(DragonDoes.Enrages, DragonPhase.Now)] = new([new(DragonKinds.Gust, 1.4), new(DragonKinds.Dust, 1.5)], new FeltShake(0.2, 1.8, 18, 120, 12)),

        // ---- the players' chains. What throwers and chains look like themselves goes by what they do (HarpoonPlay), and so does what flies at them (HarpoonShow); here is what else flies up, and how it is felt. She strikes the ground as whenever she is shot down (Crashes).
        [(DragonDoes.Harpoon, DragonPhase.Sign)] = new([new(DragonKinds.Dust, 0.35)]),
        [(DragonDoes.Harpoon, DragonPhase.Now)] = new([], new FeltShake(0.035, 0.3, 4, 18, 12)),
        [(DragonDoes.Harpoon, DragonPhase.Over)] = new([new(DragonKinds.Crash, 0.35), new(DragonKinds.Dust, 0.7)], new FeltShake(0.07, 0.4, 5, 26, 11)),
        [(DragonDoes.Chained, DragonPhase.Now)] = new([], new FeltShake(0.16, 0.7, 16, 65, 10, 0.08)),
        // For one breath it all hums, then the winches pull.
        [(DragonDoes.TornDown, DragonPhase.Sign)] = new([], new FeltShake(0.03, 0.7, 30, 90, 17)),
        [(DragonDoes.TornDown, DragonPhase.Now)] = new([], new FeltShake(0.14, 1.1, 20, 90, 12, 0.08)),
        [(DragonDoes.TornDown, DragonPhase.Over)] = new([new(DragonKinds.Sweep, 1.5, FeltFrom.Way, After: 0.1), new(DragonKinds.Dust, 1.7, After: 0.35)], new FeltShake(0.24, ChainNumbers.SlidesFor, 14, 90, 7)),
        [(DragonDoes.Bound, DragonPhase.Now)] = new([new(DragonKinds.Dust, 1.1)], new FeltShake(0.09, 0.6, 9, 45, 8)),
        [(DragonDoes.BreaksFree, DragonPhase.Now)] = new([new(DragonKinds.Gust, 1.2), new(DragonKinds.Dust, 1.4)], new FeltShake(0.3, 1, 12, 80, 9, 0.1)),
        [(DragonDoes.Links, DragonPhase.Sign)] = new([FeltLook.Fight(DragonKinds.Embers, 0.5, time: FeltLook.ToBlow)]),
        [(DragonDoes.Links, DragonPhase.Now)] = new([new(DragonKinds.Crash, 0.3), new(DragonKinds.Dust, 0.4)], new FeltShake(0.05, 0.35, 4, 22, 11)),
        // The ground tears along the strip (Cracks); this is where it comes from.
        [(DragonDoes.Whips, DragonPhase.Sign)] = new([new(DragonKinds.Dust, 0.6)], new FeltShake(0.03, 0.9, 6, 30, 14)),
        [(DragonDoes.Whips, DragonPhase.Now)] = new([new(DragonKinds.Sweep, 1.2, FeltFrom.Way), new(DragonKinds.Crash, 0.6)], new FeltShake(0.22, 0.6, 8, 50, 9, 0.12)),
    };

    /// <summary>A push of her wings that reaches so many metres or more comes from above: she hangs in the air, no wing lies on the ground, and the wind goes to all sides.</summary>
    internal const float FromAbove = 16;
    /// <summary>Its front, and what that does to the view when it is there, is the storm's (<see cref="Storm"/>); this is the beat itself.</summary>
    private static readonly Felt s_push = new([], new FeltShake(0.06, 0.4, 22, 60, 8));

    /// <summary>The looks whose seconds are their number0: what it is if nobody says it, and how much longer something of them is still there (out/dragon/fight2/LOOKS.md, "How to play them").</summary>
    private static readonly Dictionary<string, (double Own, double After)> s_timed = new()
    {
        [DragonKinds.Gathers] = (1, 1), [DragonKinds.Cracks] = (1, 6), [DragonKinds.Embers] = (1.5, 1), [DragonKinds.Seethes] = (1.5, 1),
        [DragonKinds.Swipe] = (0.45, 3), [DragonKinds.Lash] = (0.45, 3), [DragonKinds.Scrapes] = (1, 3),
        [DragonKinds.Burns] = (8, 4), [DragonKinds.Smoulders] = (8, 4),
        // It takes no number0, but its wave runs longer than its file says.
        [DragonKinds.Ring] = (0, 4),
        // Where a rock will strike it stays black for a while, and its smoke has to go.
        [DragonKinds.RockFalls] = (1.5, 3.5), [DragonKinds.RockBurns] = (4, 3), [DragonKinds.Heaves] = (0.9, 1), [DragonKinds.MeteorSign] = (2.2, 1),
    };

    /// <summary>So much of the flames of a burning place a server shows that shows less: two of three.</summary>
    private const float Simpler = 0.67f;
    /// <summary>Seconds: a fire that is over sooner takes the look of a rock's (<see cref="DragonKinds.RockBurns"/>), which is made for so short a time.</summary>
    internal const double ShortFire = 6;
    /// <summary>As large as the other: that one is made for 2.5 m, this one for 3.</summary>
    internal const double AsLarge = 3 / 2.5;

    /// <summary>How long the game has to be told that a look goes on, seconds. Left to itself it ends one after the seconds in its file, which are 1.0 to 1.6 for all of these: ground that burns for eight went out in the middle of it. Null: the file knows.</summary>
    /// <param name="time">Its number0; NaN: its own.</param>
    internal static double? Lasts(string look, double time) => s_timed.TryGetValue(look, out var timed) ? BurnsFor(look, time) + timed.After : null;
    /// <summary>The seconds it goes on for that has such a time.</summary>
    internal static double BurnsFor(string look, double time) => double.IsNaN(time) ? s_timed[look].Own : Math.Max(time, 0);

    /// <summary>Null: nothing of it is seen or felt besides her clip.</summary>
    /// <param name="reach">Metres it reaches, as far as somebody said it.</param>
    internal static Felt? Of(DragonDoes what, DragonPhase phase, float reach = 0) => (what, phase) == (DragonDoes.Gust, DragonPhase.Now) && reach >= FromAbove ? s_push : s_all.GetValueOrDefault((what, phase));

    /// <summary>The end of a blow whose sign has looks of its own: if no blow came before it, they are called off.</summary>
    internal static bool BreaksOff(DragonDoes what, DragonPhase phase) => phase == DragonPhase.Over && Of(what, DragonPhase.Over) is null && Of(what, DragonPhase.Sign) is { } sign && sign.Looks.Any(l => l.Real);

    private static readonly Felt s_nothing = new([]);

    /// <summary>What the players' games are told: all that is seen or felt, the end of what may be called off and of her storm, the fires her wings blow out, all of her charge and her dive, her death and the end of her rage, with which her glow goes out, and that the sky is red.</summary>
    internal static Felt? Told(DragonDoes what, DragonPhase phase, float reach = 0) => Of(what, phase, reach) ?? (BreaksOff(what, phase) || what is DragonDoes.Dies or DragonDoes.Cools or DragonDoes.Storm or DragonDoes.Bomb or DragonDoes.Tops or DragonDoes.RedSky or DragonDoes.Douses or DragonDoes.Charges ? s_nothing : null);

    /// <summary>The moment in which a blow comes down: that of a leap is where she lands.</summary>
    internal static DragonPhase Strikes(DragonDoes what) => what == DragonDoes.Leap ? DragonPhase.Over : DragonPhase.Now;

    /// <summary>A blow that can strike somebody. Whoever it strikes feels all of its shake, everybody else so much of it (<see cref="Bystander"/>).</summary>
    internal static bool IsBlow(DragonDoes what, DragonPhase phase) => phase == Strikes(what) && what is DragonDoes.Bite or DragonDoes.Snap or DragonDoes.Lunge or DragonDoes.WingLeft
        or DragonDoes.WingRight or DragonDoes.Tail or DragonDoes.Drop or DragonDoes.Leap or DragonDoes.Swipe or DragonDoes.Lash or DragonDoes.Kick or DragonDoes.Claw or DragonDoes.Slam
        or DragonDoes.Belly or DragonDoes.Erupts or DragonDoes.Spit or DragonDoes.Bomb or DragonDoes.Gust or DragonDoes.Rock or DragonDoes.Climbs or DragonDoes.RageBite or DragonDoes.Meteor
        or DragonDoes.Links or DragonDoes.Whips;

    internal const double Bystander = 0.5;

    /// <summary>How far a blow knocks the view of whoever it lands on, metres, by what it took of their health; one that takes them off their feet knocks half as far again.</summary>
    internal static double Knocks(double share, bool thrown) => Math.Clamp(0.8 * share, 0.03, 0.4) * (thrown ? 1.5 : 1);

    /// <summary>What happens where she is, whatever place it is said with: of a leap that is where she comes down.</summary>
    internal static bool AtHerFeet(DragonDoes what, DragonPhase phase) => (what, phase) is (DragonDoes.Leap, DragonPhase.Now) or (DragonDoes.TakesOff or DragonDoes.Beats or DragonDoes.Staggers or DragonDoes.Roars, _);

    /// <summary>Metres from her feet to the middle of her wing as it lies on the ground beside her, in the size she is modelled in.</summary>
    internal const double WingLies = 12;

    /// <summary>Higher over the ground than this many metres the wind of her wings doesn't reach it.</summary>
    internal const double WindReaches = 20;

    /// <summary>Metres the view trembles while she burns, in the fire's own nearness; and as it bursts out.</summary>
    internal static readonly FeltShake Burns = new(0.045, 0, 9, 55, 13), BurstsOut = new(0.1, 0.5, 10, 60, 11);

    /// <summary>How large a hit is played: a scratch is small, a hundredth of all her health is as large as it is made, and the greatest blows are a little more.</summary>
    internal static float HitSize(double share, DragonWeapon with) => (float)(Math.Clamp(0.55 + 0.45 * Math.Sqrt(Math.Max(0, share) / 0.01), 0.55, 1.6) * (with == DragonWeapon.Lingers ? 0.6 : 1));

    /// <summary>What one can draw of a size somebody said.</summary>
    internal static bool CanBe(float size) => size is >= 0.2f and <= 3;
    internal static float Size(float said) => float.IsFinite(said) ? Math.Clamp(said, 0.2f, 3) : 1;

    /// <summary>All the metres and sizes in this table are those of a dragon in the size she is modelled in. What a smaller one throws up and shakes is a little less, and not as much less as she is smaller: she is still tons.</summary>
    internal static float Weight(float size) => MathF.Sqrt(size);

    /// <summary>What her player wants of all this. The same switch as for the speed of a flight: Calm is for whoever gets sick of it.</summary>
    internal static double Share(FlightFeel wanted) => wanted switch { FlightFeel.Full => 1, FlightFeel.Calm => 0.35, _ => 0 };
}

/// <summary>The server to everybody near: a moment of hers, at a place.</summary>
/// <param name="Size">How big she is, 1 as she is modelled.</param>
internal sealed record DragonFeltWord(DragonDoes What, DragonPhase Phase, EntityId Body, WorldPosition At, Vector3 Way, float Hard, float Size = 1) : INetMessage<DragonFeltWord>
{
    /// <summary>In a sign: until the blow. In the moment itself: how long it goes on.</summary>
    public float Seconds { get; init; }
    /// <summary>Which way her nose points: radians about the world's up, 0 towards +z.</summary>
    public float Nose { get; init; }
    /// <summary>From <see cref="At"/> to her feet.</summary>
    public Vector3 Feet { get; init; }
    /// <summary>How long <see cref="Way"/> was before it was made one metre long: of a gob, from her mouth to where it comes down.</summary>
    public float Far { get; init; }
    /// <summary>This server shows less of its effects.</summary>
    public bool Less { get; init; }
    /// <summary>Where a rock or a meteor comes down: how much the ground rises on each metre towards +x and +z. Only in its sign.</summary>
    public Vector2 Lean { get; init; }
    /// <summary>Metres all round <see cref="At"/>, as the rules say it (<see cref="DragonSign.Reach"/>).</summary>
    public float Reach { get; init; }
    /// <summary>Of her storm, not of its end: so many metres the ground lies higher than <see cref="At"/>, <see cref="Reach"/> metres away from it, at seven bearings from +z on by way of +x. Of the sign of her dive <see cref="DiveSeen.Wide"/> metres away. Where a trench bursts: how its flames stand (<see cref="DragonShow"/>).</summary>
    public IReadOnlyList<float> Ground { get; init; } = [];
    internal const int Bearings = 7;
    /// <summary>Metres: nobody fights on ground steeper than this.</summary>
    internal const float Steepest = 30;

    /// <summary>While she charges herself up: the players near her. A player's own game doesn't know them, and the film shot goes round them (<see cref="ChargeShot"/>).</summary>
    public IReadOnlyList<EntityId> Players { get; init; } = [];
    /// <summary>No more than so many, and nobody farther away than so many metres: the eye doesn't get there.</summary>
    internal const int Most = 16;
    internal const double Films = 45;
    internal static bool Names(DragonDoes what, DragonPhase phase) => what == DragonDoes.Charges && phase != DragonPhase.Over;

    private bool Leans => (What, Phase) is (DragonDoes.Rock or DragonDoes.Meteor, DragonPhase.Sign);
    internal static bool Lies(DragonDoes what, DragonPhase phase) => what == DragonDoes.Storm && phase != DragonPhase.Over || (what, phase) is (DragonDoes.Bomb, DragonPhase.Sign) or (DragonDoes.Erupts, DragonPhase.Now);

    public void Encode(NetWriter w)
    {
        w.Byte((byte)What).Byte((byte)Phase).Entity(Body).Position(At).Single(Way.X).Single(Way.Y).Single(Way.Z).Single(Hard).Single(Size)
            .Single(Seconds).Single(Nose).Single(Feet.X).Single(Feet.Y).Single(Feet.Z).Single(Far).Bool(Less).Single(Reach);
        if (Leans) w.Single(Lean.X).Single(Lean.Y);
        if (Lies(What, Phase)) for (var i = 0; i < Bearings; i++) w.Single(i < Ground.Count ? Ground[i] : 0);
        if (!Names(What, Phase)) return;
        w.Byte((byte)Math.Min(Players.Count, Most));
        foreach (var player in Players.Take(Most)) w.Entity(player);
    }

    public static DragonFeltWord Decode(ref NetReader r)
    {
        DragonFeltWord word = new((DragonDoes)r.Byte(), (DragonPhase)r.Byte(), r.Entity(), r.Position3(), new(r.Single(), r.Single(), r.Single()), r.Single(), r.Single())
        { Seconds = r.Single(), Nose = r.Single(), Feet = new(r.Single(), r.Single(), r.Single()), Far = r.Single(), Less = r.Bool(), Reach = r.Single() };
        if (word.Leans) return word with { Lean = new(r.Single(), r.Single()) };
        if (Names(word.What, word.Phase))
        {
            var players = new EntityId[Math.Min((int)r.Byte(), Most)];
            for (var i = 0; i < players.Length; i++) players[i] = r.Entity();
            return word with { Players = players };
        }
        if (!Lies(word.What, word.Phase)) return word;
        var ground = new float[Bearings];
        for (var i = 0; i < Bearings; i++) ground[i] = r.Single();
        return word with { Ground = ground };
    }

    // A gob can cross her whole round (TossesFar along the ground, and the height of her jaws). Its sign needs both the flight and the offset to her feet.
    private bool WithinReach => What == DragonDoes.Spit
        ? Feet.Length() < DragonBreathWord.Farthest && Far is >= 0 and < DragonBreathWord.Farthest
        : Feet.Length() < 200 && Far is >= 0 and <= 200;

    /// <summary>Only what can be drawn.</summary>
    internal bool Sound => Phase <= DragonPhase.Over && double.IsFinite(At.X) && double.IsFinite(At.Y) && double.IsFinite(At.Z) && Way.Length() is < 1.01f && Hard is >= 0 and <= 1 && DragonFeel.CanBe(Size)
        && Seconds is >= 0 and <= 600 && float.IsFinite(Nose) && WithinReach && Lean.Length() < 2 && Reach is >= 0 and <= 200 && Ground.All(g => g is >= -Steepest and <= Steepest);
}

/// <summary>The server to everybody near: something struck her.</summary>
/// <param name="Away">Out of her, one metre long: that way the splinters fly.</param>
/// <param name="Size">How large it is played.</param>
/// <param name="Counts">False: it did nothing to her.</param>
internal sealed record DragonStruckWord(WorldPosition At, Vector3 Away, float Size, bool Counts) : INetMessage<DragonStruckWord>
{
    public void Encode(NetWriter w) => w.Position(At).Single(Away.X).Single(Away.Y).Single(Away.Z).Single(Size).Bool(Counts);
    public static DragonStruckWord Decode(ref NetReader r) => new(r.Position3(), new(r.Single(), r.Single(), r.Single()), r.Single(), r.Bool());

    internal bool Sound => double.IsFinite(At.X) && double.IsFinite(At.Y) && double.IsFinite(At.Z) && Math.Abs(Away.Length() - 1) < 0.01f && Size is > 0 and < 4;
}

/// <summary>The server to one player: a blow of hers landed on you. In the same step as its moment (<see cref="DragonFeltWord"/>), after it.</summary>
/// <param name="Way">Where it drives them, one metre long. Zero: nowhere.</param>
/// <param name="Share">What it took of their full health.</param>
internal sealed record DragonLandedWord(EntityId Body, DragonDoes What, Vector3 Way, float Share, bool Thrown) : INetMessage<DragonLandedWord>
{
    public void Encode(NetWriter w) => w.Entity(Body).Byte((byte)What).Single(Way.X).Single(Way.Y).Single(Way.Z).Single(Share).Bool(Thrown);
    public static DragonLandedWord Decode(ref NetReader r) => new(r.Entity(), (DragonDoes)r.Byte(), new(r.Single(), r.Single(), r.Single()), r.Single(), r.Bool());

    internal bool Sound => Enum.IsDefined(What) && Way.Length() is < 1.01f && Share is >= 0 and <= 1;
}

/// <summary>What goes through one player's view, all of it together: each blow for itself, and what trembles as long as it lasts.</summary>
internal sealed class ViewShakes
{
    /// <summary>However much comes together, the view moves no farther.</summary>
    internal const double Most = 0.75;

    private readonly record struct Run(double From, double Metres, double Seconds, double Hertz, (EntityId, DragonDoes)? Of, double Said);
    private readonly record struct Due(double At, double Metres, (EntityId, DragonDoes)? Of, double Said);

    private readonly List<Run> _runs = [];
    private readonly List<Due> _pushes = [];

    internal bool Any => _runs.Count > 0 || _pushes.Count > 0;

    /// <param name="of">Which blow of whose it is, if it may still get stronger (<see cref="Raise"/>).</param>
    internal void Add(in FeltShake shake, double share, double now, (EntityId, DragonDoes)? of = null)
    {
        if (share <= 0.01) return;
        if (shake.Metres > 0) _runs.Add(new(now + shake.After, shake.Metres * share, shake.Seconds, shake.Hertz, of, now));
        if (shake.Down > 0) _pushes.Add(new(now + shake.After, shake.Down * share, of, now));
    }

    /// <summary>A blow that was felt as by one who stands by turns out to have struck this player: what came of it since <paramref name="since"/> is so many times as strong. Only once.</summary>
    internal void Raise((EntityId, DragonDoes) of, double since, double times)
    {
        for (var i = 0; i < _runs.Count; i++)
            if (_runs[i] is var run && run.Of == of && run.Said >= since) _runs[i] = run with { Metres = run.Metres * times, Of = null };
        for (var i = 0; i < _pushes.Count; i++)
            if (_pushes[i] is var push && push.Of == of && push.Said >= since) _pushes[i] = push with { Metres = push.Metres * times, Of = null };
    }

    /// <summary>How far the view moves by now, and how quickly to and fro. <paramref name="trembles"/>: metres of what goes on just now.</summary>
    internal (double Metres, double Hertz) At(double now, double trembles = 0, double hertz = 13)
    {
        for (var i = _runs.Count - 1; i >= 0; i--)
            if (now - _runs[i].From >= _runs[i].Seconds) _runs.RemoveAt(i);
        var (sum, most) = (trembles * trembles, trembles);
        foreach (var (from, metres, seconds, quick, _, _) in _runs)
        {
            if (now < from) continue;
            // At once in full, and it dies away softly.
            var left = 1 - (now - from) / seconds;
            var much = metres * left * left;
            sum += much * much;
            if (much > most) (most, hertz) = (much, quick);
        }
        return (Math.Min(Most, Math.Sqrt(sum)), hertz);
    }

    /// <summary>The push that is due, in metres down; 0: none.</summary>
    internal double Push(double now)
    {
        var due = 0.0;
        for (var i = _pushes.Count - 1; i >= 0; i--)
        {
            if (now < _pushes[i].At) continue;
            due = Math.Max(due, _pushes[i].Metres);
            _pushes.RemoveAt(i);
        }
        return Math.Min(due, Most);
    }

    internal void Clear((EntityId, DragonDoes) of)
    {
        _runs.RemoveAll(r => r.Of == of);
        _pushes.RemoveAll(p => p.Of == of);
    }

    internal void Clear()
    {
        _runs.Clear();
        _pushes.Clear();
    }
}
