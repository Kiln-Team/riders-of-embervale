// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Plays the game's own bent grass: what steps on it or blows over it lays it away from the middle, and as that is over the game lets the blades swing back by themselves.</summary>
internal sealed class LiveGrassPresses(Logger log) : LivePresses(log, Bends, s_many, Room, "The grass doesn't bend under a dragon's wind here")
{
    /// <summary>The game's own effect. It has no picture; without grass there is nothing to see of it.</summary>
    internal static readonly VfxId Bends = VfxId.Of(new Guid("cb59355e-37b5-4faf-8529-5adc2709c42c"));
    /// <summary>The game takes 256 from everything together: whoever walks through grass needs some.</summary>
    internal const int Room = 40;
    private static readonly Count s_many = new();
}

/// <summary>What <see cref="DragonGrass"/> asks of this player's screen.</summary>
internal interface IGrassScreen
{
    /// <summary>Where this player's feet are, and how many metres over the ground. Null: nobody can tell, or not yet.</summary>
    (WorldPosition Feet, double High)? Stands();
    EffectsAmount Amount { get; }
}

/// <summary>One gust along the ground, to all sides.</summary>
/// <param name="At">Its middle. How high it is counts only against who looks on.</param>
/// <param name="Reach">Metres from there to where nothing of it is left.</param>
/// <param name="Hard">1: it lays the grass nearly flat close to its middle.</param>
/// <param name="Runs">Metres a second at which it goes out over the ground as a front that is seen: the grass goes flat as that gets to the player. 0: at once.</param>
internal readonly record struct GrassGust(WorldPosition At, double Reach, double Hard, double Runs = 0);

/// <summary>
/// The grass of a meadow goes flat outwards from a dragon who lands, takes off, hovers or beats her wings at somebody, and springs back. Only for a player near the ground: the game bends no blade higher or lower than two metres from
/// their feet, and none further away than 32 m. It is made on each player's own screen out of what the server says of her anyway (<see cref="DragonFeltWord"/>).
/// </summary>
internal sealed class DragonGrass(IPresses player, IGrassScreen screen)
{
    /// <summary>The one number for all of it, how flat the grass goes: 1 is as it was made. More lays the blades into the ground.</summary>
    internal const double Strong = 1;
    /// <summary>The middle gives way first, over so much of its reach and so strongly; after so many seconds all of it, with less in the middle, or the grass there would go into the ground.</summary>
    internal static readonly (double Wide, double Strong) First = (0.44, 0.6), All = (1, 2.6), Middle = (0.5, -1.3);
    internal const double Runs = 0.12;
    /// <summary>Seconds from its beginning until it is taken away at once: what lies flat then swings back in the game's own way. One that makes room for the next fades instead.</summary>
    internal const double Lasts = 0.65, Fades = 0.1;
    /// <summary>The game bends the grass so many metres to each side of the player, and so many above and below their feet.</summary>
    internal const double Field = 32, Near = 2;
    /// <summary>On a slope her place may be so much higher or lower for each metre away from the player, and never more than that: so far up and down her storm throws people too.</summary>
    internal const double Slope = 0.6, Steepest = 8;
    /// <summary>Two of them are in one place if there is less between them than this share of the wider one; then a softer one is nothing beside a harder one, and of two alike that come within so many seconds the first one counts.</summary>
    internal const double Together = 0.6, SameTime = 0.3;
    /// <summary>Seconds after it was said that it still waits until somebody can tell where the player is, and after which it is nothing any more: the picture hung, or it was said in another world.</summary>
    internal const double Waits = 0.3, Old = 0.6;
    /// <summary>So many words are kept while nobody looks at them.</summary>
    internal const int Kept = 64;

    private readonly ConcurrentQueue<(DragonFeltWord Word, double At)> _heard = [];
    private readonly List<(GrassGust Gust, double At)> _comes = [];
    private readonly List<Push> _all = [];
    private bool _loaded;

    private sealed class Push(IPresses player, GrassGust gust, double at)
    {
        internal readonly StillPresses Still = new(player);
        internal readonly GrassGust Gust = gust;
        internal readonly double At = at;
        /// <summary>All of it is there, or was refused, or came too late.</summary>
        internal bool Whole;
    }

    /// <summary>What a moment of hers does to the grass; null: nothing.</summary>
    internal static GrassGust? Of(DragonFeltWord word)
    {
        var hers = word.Size / DragonNumbers.MadeAt;
        return (word.What, word.Phase) switch
        {
            (DragonDoes.Gust, DragonPhase.Now) when word.Reach >= DragonFeel.FromAbove => new(word.At, StormCourse.FrontTo, 1, StormCourse.FrontRuns),
            // Out from her feet, and not from where it strikes: a little before them, where the wind of both wings meets.
            (DragonDoes.Gust, DragonPhase.Now) => new(From(1, word.Way * 3), 20 * hers, 1),
            // The wing goes flat over the ground, and pushes the air out before it.
            (DragonDoes.Swipe, DragonPhase.Now) => new(From(0.6f, Vector3.Zero), 17 * hers, 1),
            (DragonDoes.Lands or DragonDoes.Drop or DragonDoes.Crashes, DragonPhase.Now) or (DragonDoes.Leap, DragonPhase.Over) => new(word.At, 22 * hers, 1),
            (DragonDoes.TakesOff or DragonDoes.Leap, DragonPhase.Now) => new(word.At, 19 * hers, 0.9),
            // An even stroke is said with 0.3; and with less of it the higher she is.
            (DragonDoes.Beats, DragonPhase.Now) => new(word.At, 18 * hers, 0.8 * Math.Min(1, word.Hard / 0.3)),
            (DragonDoes.Winds, DragonPhase.Now) => new(word.At, 18 * hers, 0.8 * word.Hard),
            // As the front of dust goes over it.
            (DragonDoes.Bomb, DragonPhase.Now) => new(word.At, 43, 1, DiveSeen.FrontRuns),
            _ => null,
        };

        WorldPosition From(float toFeet, Vector3 on) => new(word.At.X + word.Feet.X * toFeet + on.X, word.At.Y, word.At.Z + word.Feet.Z * toFeet + on.Z);
    }

    /// <summary>Any thread.</summary>
    /// <param name="now">By the clock of <see cref="Step"/>.</param>
    internal void Hear(DragonFeltWord word, double now)
    {
        if (!word.Sound) return;
        while (_heard.Count >= Kept && _heard.TryDequeue(out _)) { }
        _heard.Enqueue((word, now));
    }

    internal bool Any => !_heard.IsEmpty || _comes.Count > 0 || _all.Count > 0;
    internal int Presses => _all.Sum(static p => p.Still.Many);

    /// <summary>The game's main thread, at every step of the world on this screen.</summary>
    internal void Step(double now)
    {
        while (_heard.TryDequeue(out var heard))
        {
            // The first word of a fight is a roar or a sign: by her first blow it is there.
            if (!_loaded) player.Loads();
            _loaded = true;
            if (Of(heard.Word) is { Hard: >= 0.1 } gust) _comes.Add((gust, heard.At));
        }
        foreach (var push in _all)
        {
            push.Still.Step(now, true);
            if (push.Whole || now < push.At + Runs) continue;
            push.Whole = true;
            // After a picture that hung for so long, or in the next world, it is over.
            if (now < push.At + Lasts) Lays(push, All, Middle);
        }
        _all.RemoveAll(static p => p.Whole && p.Still.Many == 0);
        if (!_comes.Exists(c => c.At <= now)) return;
        var stands = screen.Stands();
        for (var i = 0; i < _comes.Count; i++)
        {
            var (gust, at) = _comes[i];
            if (now < at || stands is null && now - at < Waits) continue;
            _comes.RemoveAt(i--);
            if (stands is not { } here || now - at >= Old) continue;
            // A front has to get to them first.
            if (gust.Runs > 0) _comes.Add((gust with { Runs = 0 }, at + Math.Min(Between(gust.At, here.Feet), gust.Reach) / gust.Runs));
            else Begins(gust, here.Feet, here.High, now);
        }
    }

    private void Begins(in GrassGust gust, WorldPosition feet, double high, double now)
    {
        var (far, up) = (Between(gust.At, feet), Math.Abs(gust.At.Y - feet.Y));
        var share = AirBurst.Share(screen.Amount);
        // What is no number is none of these.
        if (!(share > 0 && Math.Abs(high) <= Near && far - gust.Reach < Field && up <= Math.Min(Near + Slope * far, Steepest))) return;
        var (at, wide, hard) = (gust.At, gust.Reach, gust.Hard * share);
        foreach (var other in _all.Where(o => Between(o.Gust.At, at) < Together * Math.Max(o.Gust.Reach, wide)).ToArray())
        {
            if (other.Gust.Hard > hard || other.Gust.Hard == hard && now - other.At < SameTime) return;
            other.Still.Ends();
            _all.Remove(other);
        }
        // For the whole of it or not at all, and those that have only begun need the rest of theirs still.
        if (player.Free - 2 * _all.Count(static o => !o.Whole) < 3) return;
        // The game measures how far each blade is away from the middle in all three directions, and has one height for all of them.
        var push = new Push(player, gust with { At = at with { Y = feet.Y }, Hard = hard }, now);
        if (Lays(push, First, default)) _all.Add(push);
    }

    private bool Lays(Push push, (double Wide, double Strong) one, (double Wide, double Strong) inner)
    {
        var (wide, hard) = (push.Gust.Reach, push.Gust.Hard * Strong);
        return push.Still.Lays(push.Gust.At, one.Wide * wide, one.Strong * hard, Fades, push.At + Lasts, inner.Wide * wide, inner.Strong * hard);
    }

    private static double Between(WorldPosition a, WorldPosition b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Z - b.Z, 2));

    /// <summary>The world goes, or something went wrong: nothing of it stays.</summary>
    internal void End()
    {
        _heard.Clear();
        _comes.Clear();
        foreach (var push in _all) push.Still.Ends();
        _all.Clear();
        _loaded = false;
    }
}

/// <summary>This player, as their own game draws them.</summary>
internal sealed class LiveGrassScreen(Logger log) : IGrassScreen
{
    private bool _said;

    /// <summary>Asked only when a gust is there, a few times a second in the thick of a fight: the ground under one place, of cells Kiln keeps for a quarter of a second.</summary>
    public (WorldPosition Feet, double High)? Stands()
    {
        try
        {
            if (!Client.HasLocalPlayer || !Queries.CellsAvailable || Vfx.ScreenSlotOf(Client.LocalPlayer, Slot.Root, out _) is not { } drawn) return null;
            var feet = drawn.Position;
            // A foot may be drawn a little in the ground.
            return Queries.GroundHeight(WorldKind.Client, feet with { Y = feet.Y + 0.5 }, 0.5 + DragonGrass.Near) is { Ok: true, Found: true } ground ? (feet, feet.Y - ground.Height) : null;
        }
        // The grass alone goes without, and not her fire and all the rest of her that is shown in the same step.
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            if (!_said) log.Info($"The grass doesn't bend under a dragon's wind: nobody can tell where this player stands: {e.Message}");
            _said = true;
            return null;
        }
    }

    public EffectsAmount Amount => HorseEffects.Amount();
}
