// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The numbers of a look that lies along a chain (shaders/harpoon.hlsl says what each is for).</summary>
/// <param name="Long">Metres from where it begins to the other end.</param>
/// <param name="Goes">How long it goes on, in seconds; of the bolt, metres a second.</param>
/// <param name="Falls">Of the bolt: metres a second it falls faster with each second.</param>
/// <param name="FarHigh">Metres from the other end down to the ground, and <paramref name="High"/> from where it begins. 0: nobody knows.</param>
internal readonly record struct HarpoonLine(float Long = 0, float Goes = 0, float Falls = 0, float FarHigh = 0, float High = 0);

/// <summary>What lets one player hear the harpoons, and see what flies at them.</summary>
internal interface IHarpoonScreen
{
    SoundHandle Plays(DragonCue cue, WorldPosition from, double loud);
    /// <param name="fades">Seconds.</param>
    void Stops(SoundHandle sound, double fades);
    /// <summary>A look that begins there and goes that way.</summary>
    /// <param name="way">One metre long.</param>
    /// <param name="lasts">Seconds after which nothing new comes of it, and its light goes out. Null: as long as it is made for.</param>
    VfxHandle Shows(string look, WorldPosition at, Vector3 way, in HarpoonLine line, double? lasts = null);
    /// <summary>Nothing new comes of it; what flies already flies on.</summary>
    void Stops(VfxHandle look);
    /// <summary>Metres from there down to the ground. 0: nobody knows.</summary>
    float Over(WorldPosition at);
    /// <summary>The point she turns about on this screen, how she is turned and how fast she goes. Null: it doesn't draw her.</summary>
    (WorldPosition At, Quaternion Turn, Vector3 Goes)? Her(EntityId dragon);
}

/// <summary>
/// What one player hears of the harpoon throwers and their chains, and what flies at them there: sparks, dust and molten iron (art/harpoon/looks.py). Nothing is sent for it: each game works it out of what it knows about them
/// anyway (<see cref="ChainPicture"/>), so whoever shoots hears and sees it in the moment of the click, and a chain tears where this screen draws it. Only what has just begun: whoever comes later doesn't get all that has been. Her
/// own voice is the server's business (HuntMind.Chains.cs).
/// </summary>
internal sealed class HarpoonShow(IHarpoonScreen screen)
{
    // How loud each of them is stands in art/sound/cues.py.
    internal static readonly DragonCue
        Wakes = new("harpoon-wakes", 60), Winds = new("harpoon-winds", 40), Shoots = new("harpoon-shoots", 120), Runs = new("harpoon-runs", 60), Hits = new("harpoon-hits", 150), Tight = new("harpoon-tight", 150),
        Strains = new("harpoon-strains", 90), Pulls = new("harpoon-pulls", 120), Falls = new("harpoon-falls", 60), Whips = new("harpoon-whips", 90), Breaks = new("harpoon-breaks", 90),
        // Two chains burst one after the other, and never alike: so each of the two takes is a sound of its own.
        Tears = new("harpoon-tears", 200), TearsToo = new("harpoon-tears-too", 200);
    internal static readonly IReadOnlyList<DragonCue> Cues = [Wakes, Winds, Shoots, Runs, Hits, Tight, Strains, Pulls, Falls, Whips, Breaks, Tears, TearsToo];

    /// <summary>What flies, by its names in blocks/harpoon.vfx.json: as the bolt leaves, and off the drum; as it goes into her; off the whole chain as that snaps tight; what drips off a hot one; and as it tears, or bursts in molten iron.</summary>
    internal const string Leaves = "harpoon-shoots", Drum = "harpoon-drum", Strikes = "harpoon-strikes", Snaps = "harpoon-tight", Drips = "harpoon-glows", Rips = "harpoon-tears", Bursts = "harpoon-melts";
    internal static readonly IReadOnlyList<string> Looks = [Leaves, Drum, Strikes, Snaps, Drips, Rips, Bursts];
    /// <summary>On the thrower, from the place it turns about: the middle of the drum, which turns with it but doesn't tilt; and its front roller, over which the chain leaves it (art/harpoon/thrower.py).</summary>
    internal static readonly Vector3 DrumAt = new(0, -0.5f, 0.6f), RollerAt = new(0, ChainNumbers.RunsHigh, 1.25f);

    /// <summary>What began longer ago than this has been, or never will be.</summary>
    internal const double Fresh = 0.5;
    /// <summary>Seconds: the chain is tight so long after the bolt is home; the second winch comes in so long after the first; and a chain that falls is on the ground after so long.</summary>
    internal const double TightAfter = 0.2, PullsAfter = 0.33, FallsAfter = 0.45;
    /// <summary>The end of a burst chain strikes the ground so long after its sound has begun (the recording has it there).</summary>
    internal const double WhipStrikes = 0.45;
    /// <summary>The softer of the two that burst; the second winch; and a chain that only falls out of her.</summary>
    internal const double Softer = 0.8, Drops = 0.55;
    /// <summary>How far the pull has to have gone down before it counts as another jerk; and no chain groans anew sooner than this.</summary>
    private const float Rises = 0.25f, Jerks = 0.6f;
    private const double StrainsEvery = 1.5;

    private sealed class One
    {
        internal ThrowerDoes Does;
        internal ChainDoes Chain;
        /// <summary>The bolt that flies and has been heard. -1: none flies.</summary>
        internal int Shot = -1;
        internal bool Active, Wound, Whipped;
        internal SoundHandle Runs, Strains;
        /// <summary>The sparks off its drum, and what drips off its chain.</summary>
        internal VfxHandle Drum, Drips;
        internal double StrainsAt = double.NegativeInfinity;
        /// <summary>The least she has pulled at it since her last jerk.</summary>
        internal float Low = 1;
    }

    private readonly One[] _all = [new(), new()];
    private readonly List<(double At, int Index, Action<double> Does)> _due = [];
    /// <summary>On the ground she heaves at both chains at once: they groan in turns.</summary>
    private int _heaves;
    private double _heavedAt = double.NegativeInfinity;

    /// <summary>Even after the last word, one more step is needed to stop sounds and sparks.</summary>
    internal bool Any => _all[0].Active || _all[1].Active;

    /// <summary>In the round of this screen.</summary>
    /// <param name="all">The two throwers.</param>
    /// <param name="eyes">How this player looks: the picture that is drawn at the same time goes by what is worked out here.</param>
    internal void Step(IReadOnlyList<ChainPicture> all, double now, Func<Vector3?>? eyes = null)
    {
        for (var i = 0; i < _all.Length; i++)
        {
            // Also one that nobody draws, for it is out of the picture: its end goes on, and is heard where it is.
            _ = all[i].Of(now, eyes);
            if (all[i].Now(now) is not { } view)
            {
                Forgets(i);
                continue;
            }
            _all[i].Active = true;
            var (does, chained) = all[i].Seconds(now);
            Thrower(_all[i], view, does);
            Bolt(_all[i], view, all[i], now);
            Chain(i, view, chained, all, now);
        }
        for (var i = _due.Count - 1; i >= 0; i--)
            if (_due[i] is var due && due.At <= now)
            {
                _due.RemoveAt(i);
                if (now - due.At < Fresh) due.Does(now);
            }
    }

    /// <summary>Another world, or none: what goes on longer is quiet.</summary>
    internal void End()
    {
        for (var i = 0; i < _all.Length; i++) Forgets(i);
        _heavedAt = double.NegativeInfinity;
    }

    private void Forgets(int i)
    {
        if (!_all[i].Active) return;
        Quiet(ref _all[i].Runs, 0.1);
        Quiet(ref _all[i].Strains, 0.3);
        Ends(ref _all[i].Drum);
        Ends(ref _all[i].Drips);
        _all[i] = new();
        _due.RemoveAll(d => d.Index == i);
    }

    private void Quiet(ref SoundHandle sound, double fades)
    {
        if (sound != SoundHandle.None) screen.Stops(sound, fades);
        sound = SoundHandle.None;
    }

    private void Ends(ref VfxHandle look)
    {
        if (look != VfxHandle.None) screen.Stops(look);
        look = VfxHandle.None;
    }

    private void Later(double at, int i, Action<double> does) => _due.Add((at, i, does));
    private void Later(double at, int i, DragonCue cue, WorldPosition from, double loud) => Later(at, i, _ => screen.Plays(cue, from, loud));

    private void Thrower(One one, in HarpoonView view, double since)
    {
        if (view.Does != one.Does)
        {
            (one.Does, one.Wound) = (view.Does, false);
            var cue = view.Does switch { ThrowerDoes.Wakes => Wakes, ThrowerDoes.Winds => Winds, ThrowerDoes.Breaks => Breaks, _ => null };
            if (cue is not null && since < Fresh) screen.Plays(cue, view.Pivot, 1);
        }
        // After a miss the crank turns once its chain is on the drum again.
        if (view is not { Does: ThrowerDoes.Rewinds, Taken: true } || one.Wound || since < HarpoonPlay.WoundIn) return;
        one.Wound = true;
        if (since < HarpoonPlay.WoundIn + Fresh) screen.Plays(Winds, view.Pivot, 1);
    }

    /// <summary>The shot, and the chain that runs out behind it for as long as it flies.</summary>
    private void Bolt(One one, in HarpoonView view, ChainPicture picture, double now)
    {
        if (picture.Flies(now) is not { } bolt)
        {
            one.Shot = -1;
            Quiet(ref one.Runs, 0.06);
            Ends(ref one.Drum);
            return;
        }
        if (one.Shot == bolt.Shot) return;
        one.Shot = bolt.Shot;
        Quiet(ref one.Runs, 0.06);
        Ends(ref one.Drum);
        if (bolt.For >= Fresh) return;
        screen.Plays(Shoots, view.Pivot, 1);
        one.Runs = screen.Plays(Runs, view.Pivot, 1);
        var far = Far(view, bolt.Way);
        var level = Vector3.Normalize(bolt.Way with { Y = 0 } is var flat && flat.LengthSquared() > 1e-6f ? flat : new(MathF.Sin(view.Ahead), 0, MathF.Cos(view.Ahead)));
        screen.Shows(Leaves, On(view, ChainBolt.InItsRail(bolt.Way)), bolt.Way, new(far, ChainNumbers.BoltFast, ChainNumbers.BoltFalls));
        one.Drum = screen.Shows(Drum, On(view, new Vector3(level.X * DrumAt.Z, DrumAt.Y, level.Z * DrumAt.Z)), level, new(Goes: far / ChainNumbers.BoltFast), far / ChainNumbers.BoltFast);
    }

    /// <summary>So far a bolt flies that is shot that way: to her, by where this screen draws her; else as far as its chain goes.</summary>
    private float Far(in HarpoonView view, Vector3 way)
    {
        var far = ChainNumbers.BoltFar;
        if (screen.Her(view.Dragon) is { } her && ChainPicture.Meets(new(ChainBolt.InItsRail(way), way), From(view, her.At), her.Turn, her.Goes) is { } meets) far = meets.Far;
        return MathF.Max(far - ChainBolt.Leaves, 1);
    }

    private void Chain(int i, in HarpoonView view, double since, IReadOnlyList<ChainPicture> all, double now)
    {
        var (one, other, was) = (_all[i], _all[1 - i], _all[i].Chain);
        one.Chain = view.Chained;
        if (view.Chained != was)
        {
            one.Whipped = false;
            if (since < Fresh) Begins(i, view, was, other.Chain, all[i], now);
        }
        // Its end strikes the ground at the far end of the strip; the sound swells until then.
        if (view.Chained == ChainDoes.Whips && !one.Whipped && since >= ChainNumbers.WhipSign + ChainNumbers.WhipGoes - WhipStrikes)
        {
            one.Whipped = true;
            if (since < ChainNumbers.WhipSign + ChainNumbers.WhipGoes) screen.Plays(Whips, On(view, view.Strip * (ChainNumbers.WhipLong / 2), -ChainNumbers.PivotHigh), 1);
        }
        // Once her rage has begun where she lies its music plays, and they don't groan any more: then the server says how long they still hold.
        var (hangs, lies) = (view.Chained is ChainDoes.Snaps or ChainDoes.Holds, view is { Chained: ChainDoes.Binds, ChainLasts: 0 });
        if (!hangs && !lies)
        {
            one.Low = 1;
            Quiet(ref one.Strains, 0.15);
            if (view.Chained != ChainDoes.Glows) Ends(ref one.Drips);
            return;
        }
        one.Low = Math.Min(one.Low, view.Pull);
        if (view.Pull < Jerks || view.Pull < one.Low + Rises) return;
        one.Low = 1;
        if (hangs) Groans(one, view, now);
        else if (now - _heavedAt > StrainsEvery / 2)
        {
            _heavedAt = now;
            var turn = _heaves++ % 2;
            if (all[turn].Now(now) is { Chained: ChainDoes.Binds } its) Groans(_all[turn], its, now);
        }
    }

    /// <summary>It has just begun to do that.</summary>
    private void Begins(int i, in HarpoonView view, ChainDoes was, ChainDoes other, ChainPicture picture, double now)
    {
        switch (view.Chained)
        {
            case ChainDoes.Snaps or ChainDoes.Holds or ChainDoes.Taut when !(was is ChainDoes.Snaps or ChainDoes.Holds or ChainDoes.Taut or ChainDoes.Pulls or ChainDoes.Binds or ChainDoes.Glows):
                // The end of its chain is still on the way there.
                var (home, post) = (picture.Home(now) ?? End(view, picture, now), PostOf(view));
                screen.Plays(Hits, home, 1);
                screen.Shows(Strikes, home, Way(From(view, home), view), default);
                Later(now + TightAfter, i, later =>
                {
                    screen.Plays(Tight, post, 1);
                    Shakes(picture, later);
                });
                break;
            case ChainDoes.Pulls:
                var (at, loud) = (view.Pivot, i == 0 ? 1 : Softer);
                Later(now + i * PullsAfter, i, later =>
                {
                    screen.Plays(Pulls, at, loud);
                    Shakes(picture, later);
                });
                break;
            case ChainDoes.Glows:
                Ends(ref _all[i].Drips);
                _all[i].Drips = Along(Drips, view, picture, now, Math.Max(view.ChainLasts - view.ChainIn, 0.1f));
                break;
            // Torn off where the bolt sits.
            case ChainDoes.Whips:
                Along(Rips, view, picture, now);
                break;
            case ChainDoes.Falls:
                Later(now + FallsAfter, i, Falls, On(view, view.Ended / 2, view.Under), 1);
                break;
            case ChainDoes.Drops:
                Later(now + FallsAfter, i, Falls, On(view, picture.End(now) / 2, -ChainNumbers.PivotHigh), Drops);
                break;
            // As she gets up her neck comes free, then her wing.
            case ChainDoes.Tears:
                Along(Rips, view, picture, now);
                Across(Rips, other == ChainDoes.Tears ? HarpoonBonds.WingTears : HarpoonBonds.NeckTears, view);
                if (other == ChainDoes.Tears) screen.Plays(TearsToo, End(view, picture, now), Softer);
                else screen.Plays(Tears, End(view, picture, now), 1);
                break;
            // In her rage each has a moment of its own, and the second one goes with her roar.
            case ChainDoes.Melts:
                Along(Bursts, view, picture, now);
                Across(Bursts, other == ChainDoes.Melts ? HarpoonBonds.NeckBursts : HarpoonBonds.WingBursts, view);
                if (other == ChainDoes.Melts) screen.Plays(TearsToo, End(view, picture, now), 1);
                else screen.Plays(Tears, End(view, picture, now), Softer);
                break;
        }
    }

    /// <summary>Rust and dust fly off all of the chain, from the thrower on, as it is just now.</summary>
    private void Shakes(ChainPicture picture, double now)
    {
        if (picture.Now(now) is not { } view) return;
        var (end, roller) = (picture.End(now), Roller(view, picture, now));
        screen.Shows(Snaps, On(view, roller), Way(end - roller, view), new((end - roller).Length(), 0, 0, screen.Over(On(view, end)), screen.Over(On(view, roller))));
    }

    /// <summary>Something along all of a chain, from her to the thrower.</summary>
    /// <param name="goes">Seconds. Null: as long as it is made for.</param>
    private VfxHandle Along(string look, in HarpoonView view, ChainPicture picture, double now, float? goes = null)
    {
        var (end, roller) = (picture.End(now), Roller(view, picture, now));
        return screen.Shows(look, On(view, end), Way(roller - end, view), new((roller - end).Length(), goes ?? 0, 0, screen.Over(On(view, roller)), screen.Over(On(view, end))), goes);
    }

    /// <summary>And over her own body, to both sides, where one of the chains across her goes.</summary>
    private void Across(string look, in HarpoonBonds.Across goes, in HarpoonView view)
    {
        if (screen.Her(view.Dragon) is not { } her) return;
        var (body, mirrors) = (her, view.Left ? 1 : -1);
        var from = Hers(goes.From);
        foreach (var end in (Vector3[])[goes.To, goes.AndTo])
        {
            var to = Hers(end);
            Vector3 along = new((float)(to.X - from.X), (float)(to.Y - from.Y), (float)(to.Z - from.Z));
            screen.Shows(look, from, Vector3.Normalize(along), new(along.Length(), High: goes.From.Y));
        }

        // From her root: what is known of her is the point she turns about.
        WorldPosition Hers(Vector3 at)
        {
            var off = Vector3.Transform(at with { X = at.X * mirrors } - DragonNumbers.Turns, body.Turn);
            return new(body.At.X + off.X, body.At.Y + off.Y, body.At.Z + off.Z);
        }
    }

    /// <summary>The thrower's front roller, from the place it turns about.</summary>
    private static Vector3 Roller(in HarpoonView view, ChainPicture picture, double now)
    {
        var (turn, tilt) = picture.Of(now)?.Lies ?? default;
        return Vector3.Transform(RollerAt, Quaternion.CreateFromAxisAngle(Vector3.UnitY, view.Ahead + turn * MathF.PI / 180) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -tilt * MathF.PI / 180));
    }

    private static Vector3 Way(Vector3 along, in HarpoonView view) => along.LengthSquared() > 1e-4f ? Vector3.Normalize(along) : new(MathF.Sin(view.Ahead), 0, MathF.Cos(view.Ahead));
    private static Vector3 From(in HarpoonView view, WorldPosition at) => new((float)(at.X - view.Pivot.X), (float)(at.Y - view.Pivot.Y), (float)(at.Z - view.Pivot.Z));

    /// <summary>With each jerk anew, and never two at once in one chain.</summary>
    private void Groans(One one, in HarpoonView view, double now)
    {
        if (now - one.StrainsAt < StrainsEvery) return;
        one.StrainsAt = now;
        Quiet(ref one.Strains, 0.3);
        one.Strains = screen.Plays(Strains, view.Pivot, 1);
    }

    /// <summary>Where this screen draws the end of its chain.</summary>
    private static WorldPosition End(in HarpoonView view, ChainPicture picture, double now) => On(view, picture.End(now));
    private static WorldPosition On(in HarpoonView view, Vector3 off) => On(view, off, off.Y);
    private static WorldPosition On(in HarpoonView view, Vector3 off, float up) => new(view.Pivot.X + off.X, view.Pivot.Y + up, view.Pivot.Z + off.Z);

    /// <summary>The foot of the post a thrower belongs to: behind it, and nearer to the other one.</summary>
    internal static WorldPosition PostOf(in HarpoonView view)
    {
        var (sin, cos) = MathF.SinCos(view.Ahead);
        var side = new Vector3(cos, 0, -sin) * (view.Index == 0 ? ChainNumbers.Outwards : -ChainNumbers.Outwards);
        return On(view, -new Vector3(sin, 0, cos) * ChainNumbers.Ahead - side, -ChainNumbers.PivotHigh);
    }
}
