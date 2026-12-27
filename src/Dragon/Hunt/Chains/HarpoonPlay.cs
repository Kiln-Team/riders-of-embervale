// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The names of what the harpoon throwers are made of, and which state each of them shows at which second. The models, their clips and what of the chain is only seen are art/harpoon's; what is one state there and several things
/// here, or the other way round, comes together in this one place.
/// </summary>
internal static class HarpoonPlay
{
    /// <summary>A thrower's one hard side, a thing: it carries the thrower, and the prompt.</summary>
    internal const string Solid = "kiln-warhorse.harpoon-solid";
    /// <summary>The first of the two belongs to the post that <see cref="TrapParts.Side"/> calls so, as with the posts.</summary>
    internal static readonly string[] Tops = ["harpoon-thrower-b", "harpoon-thrower-a"];
    internal const string Chain = "harpoon-chain";
    /// <summary>The same chain once more, only its glow: beside the other one as long as it is hot.</summary>
    internal const string Glow = "harpoon-heat";
    /// <summary>What that one wears: its creature has the body of the chain, and the iron with it.</summary>
    internal static readonly Guid GlowLooks = HorseModels.IdOf("models/harpoon/heat");
    /// <summary>Nothing of a chain is to be seen.</summary>
    internal const string ChainWaits = "chain_waits";

    /// <summary>The number of a graph that turns a thrower and its chain, in degrees round the upright from the way it stands; how far up; how many metres of it are out; how much it hangs through; how much of it is still on
    /// the drum; and how far the glow has run along it from her.</summary>
    internal const string Turn = "harpoonTurn", Tilt = "harpoonTilt", Long = "chainLong", Slack = "chainSlack", Coil = "harpoonCoil", Heat = "chainHeat";

    /// <summary>What a player does there: the crank, with the kick of a shot beside it, and both hands on the grips (<see cref="HarpoonPoses"/>).</summary>
    internal const string Cranks = "harpoon_winds", Aims = "harpoon_aims";

    /// <summary>Seconds of the clips that end by themselves and go over into another: here the other one is asked for as they do, for whoever comes by later would see them from their beginning.</summary>
    internal const double SnapsFor = 1.6, FallsFor = 0.9;
    /// <summary>So long the torn pieces fly and fall, and a melted one drips; after that nothing of it is there any more. One that only falls is drawn in over the ground meanwhile.</summary>
    internal const double TearsFor = 2.2, MeltsFor = 2.2, DropsFor = 2.2, CoolsIn = 1.9;
    /// <summary>After a miss, from the moment in which its bow is slack again: it is wound once more, while the last of its chain comes in. So long after the crank began to turn the bolt lies in its rail; and so long after it missed
    /// all of its chain is on the drum, which is a little before that, however far it has flown.</summary>
    internal const double WoundIn = ChainNumbers.Rewinds - ChainNumbers.Shoots - ChainNumbers.Winds, LiesIn = 0.9, HomeIn = 1.1;

    /// <param name="taken">Somebody stands at it: else nobody turns the crank.</param>
    internal static string Top(ThrowerDoes does, double since, bool taken) => does switch
    {
        ThrowerDoes.Wakes => "thrower_wakes",
        ThrowerDoes.Stands => "thrower_stands",
        ThrowerDoes.Winds => "thrower_winds",
        ThrowerDoes.Rewinds => taken && since >= WoundIn ? "thrower_winds" : "thrower_stands",
        ThrowerDoes.Loaded => "thrower_loaded",
        ThrowerDoes.Shoots => "thrower_shoots",
        ThrowerDoes.Holds => "thrower_holds",
        ThrowerDoes.Breaks => "thrower_breaks",
        ThrowerDoes.Broken => "thrower_broken",
        _ => "thrower_sleeps",
    };

    internal static string ChainOf(ThrowerDoes top, double topFor, bool taken, ChainDoes does, double since, double lasts) => does switch
    {
        // Stretched behind its bolt it only trembles. The wave of chain_flies swings it to both sides, and whoever shot looks along it: they would see lumps beside the line.
        ChainDoes.Flies => "chain_holds",
        ChainDoes.Falls => since < FallsFor ? "chain_falls" : since < HomeIn ? "chain_lies" : InItsRail(top, topFor, taken) ? "chain_rests" : ChainWaits,
        ChainDoes.Snaps => "chain_snaps",
        // The wave of the jerk still runs in it.
        ChainDoes.Holds => since < SnapsFor - ChainNumbers.Snaps ? "chain_snaps" : lasts > 0 && since > lasts - ChainNumbers.GetsHot ? "chain_strains" : "chain_holds",
        ChainDoes.Taut or ChainDoes.Pulls or ChainDoes.Glows => "chain_strains",
        ChainDoes.Binds => "chain_holds",
        ChainDoes.Melts => "chain_melts",
        ChainDoes.Whips => "chain_bursts",
        ChainDoes.Tears => since < TearsFor ? "chain_tears" : ChainWaits,
        ChainDoes.Drops => since < FallsFor ? "chain_falls" : since < DropsFor ? "chain_lies" : ChainWaits,
        _ => InItsRail(top, topFor, taken) ? "chain_rests" : ChainWaits,
    };

    private static bool InItsRail(ThrowerDoes top, double topFor, bool taken) => top == ThrowerDoes.Loaded || top == ThrowerDoes.Winds && topFor >= LiesIn || top == ThrowerDoes.Rewinds && taken && topFor >= WoundIn + LiesIn;

    /// <summary>All there is, for whoever makes them or looks for them.</summary>
    internal static readonly IReadOnlyList<string> TopStates = ["thrower_sleeps", "thrower_wakes", "thrower_stands", "thrower_winds", "thrower_loaded", "thrower_shoots", "thrower_holds", "thrower_breaks", "thrower_broken"],
        ChainStates = [ChainWaits, "chain_rests", "chain_flies", "chain_falls", "chain_lies", "chain_snaps", "chain_holds", "chain_strains", "chain_bursts", "chain_tears", "chain_melts"];

    /// <summary>
    /// How a post leans, degrees: towards her while a chain pulls at its thrower, trembling with each of her pulls, and crooked after one has burst there.
    /// </summary>
    /// <param name="to">Which way she is from it, level and one metre long, in the axes of the post.</param>
    internal static Quaternion Leans(HuntThrower thrower, float pull, Vector3 to, double clock)
    {
        var holds = thrower.Chain is ChainDoes.Snaps or ChainDoes.Holds or ChainDoes.Taut or ChainDoes.Pulls;
        var degrees = holds ? ChainNumbers.PostLeans * (0.55f + 0.45f * pull) + 0.35f * pull * MathF.Sin((float)(clock * 41)) : thrower.Does is ThrowerDoes.Breaks or ThrowerDoes.Broken && thrower.Chain != ChainDoes.None ? ChainNumbers.PostCrooked : 0;
        return degrees == 0 || to.LengthSquared() < 0.01f ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.Normalize(new(to.Z, 0, -to.X)), degrees * MathF.PI / 180);
    }

    /// <summary>To the players: how this one is. Whose own it is comes to that for each of them.</summary>
    internal static HarpoonView View(HuntThrower thrower, HuntMind mind, EntityId top, EntityId chain, EntityId dragon, Func<Vector3, WorldPosition> world, Func<WorldPosition, double?> ground, Vector3 ahead, EntityId glow) =>
        new((byte)thrower.Index, top, chain, dragon, world(thrower.Pivot), MathF.Atan2(ahead.X, ahead.Z))
        {
            Does = thrower.Does, In = (float)thrower.In, Taken = !thrower.Who.IsNone, Glow = glow, Looks = Level(thrower.Looks), Chained = thrower.Chain, ChainIn = (float)(thrower.Bolt is null ? thrower.ChainIn : thrower.Age),
            ChainLasts = (float)thrower.ChainLasts, Shot = (ushort)thrower.Shot, Way = thrower.Bolt?.Way ?? Vector3.UnitZ, Sits = (byte)thrower.Sits, Ended = thrower.Chain == ChainDoes.Falls ? thrower.Ended - thrower.Pivot : default, Under = Under(thrower, world, ground),
            Strip = Level(thrower.Strip.Way), Pull = Holds(thrower) ? mind.ChainPull : 0, Heat = HeatOf(thrower, mind.ChainHeat), Left = mind.TiedLeft,
        };

    /// <summary>How far the glow has run along it, from her to the thrower: 0 to 1. As it melts all of it glows.</summary>
    /// <param name="heat">Of the chains that hold her (<see cref="HuntMind.ChainHeat"/>).</param>
    internal static float HeatOf(HuntThrower thrower, float heat) => thrower.Chain == ChainDoes.Melts ? 1 : Holds(thrower) ? heat : 0;
    /// <summary>And how hot that is, for its light (<see cref="ChainLooks.Heat"/>). What has melted off goes dark as it falls.</summary>
    internal static float LightOf(HuntThrower thrower, float heat) => thrower.Chain == ChainDoes.Melts ? (float)Math.Clamp(1 - thrower.ChainIn / CoolsIn, 0, 1) : HeatOf(thrower, heat);

    private static float Under(HuntThrower thrower, Func<Vector3, WorldPosition> world, Func<WorldPosition, double?> ground)
    {
        if (thrower.Chain != ChainDoes.Falls) return -ChainNumbers.PivotHigh;
        var at = world(thrower.Ended);
        return ground(at with { Y = at.Y + 1 }) is { } high ? (float)Math.Clamp(high - world(thrower.Pivot).Y, -100, 100) : -ChainNumbers.PivotHigh;
    }

    private static bool Holds(HuntThrower thrower) => thrower.Chain is >= ChainDoes.Snaps and not (ChainDoes.Tears or ChainDoes.Drops or ChainDoes.Melts);
    private static Vector3 Level(Vector3 way) => way.LengthSquared() > 1e-4f ? Vector3.Normalize(way) : Vector3.UnitZ;
}
