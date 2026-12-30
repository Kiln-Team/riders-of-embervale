// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Somebody's meat on its way from their bag to the ground, as long as the test lets it.</summary>
internal sealed class FakeFeeding(uint from) : IFeeding
{
    internal int Started, Ended;
    internal WorldPosition Began;
    internal double BeganYaw;
    public uint From => from;
    public Fed Is { get; internal set; } = Fed.Ready;
    public bool Gave { get; internal set; }
    public double Since { get; internal set; }
    public double Worth => 1;

    public void Starts(WorldPosition animal, double yaw)
    {
        if (Is != Fed.Ready) return;
        (Is, Began, BeganYaw) = (Fed.Runs, animal, yaw);
        Started++;
    }

    public void Ends()
    {
        Is = Fed.Over;
        Ended++;
    }

    /// <summary>As Feeding does: it lies from 1.30 on, and their clip is over at 4.5.</summary>
    internal void Step(double seconds)
    {
        if (Is is not (Fed.Runs or Fed.Given)) return;
        Since += seconds;
        if (Since >= 1.3) (Is, Gave) = (Fed.Given, true);
        if (Since >= 4.5) Is = Fed.Over;
    }
}

/// <summary>A flat bank for the mind of one that waits at the water (src/Wild/Bait/BaitMind.cs): what it said and did to people.</summary>
internal sealed class FakeBait : IPlayHost
{
    internal bool Meat, Wet;
    public Shore? Shore { get; internal set; }
    internal List<Call> Calls { get; } = [];
    internal List<(EntityId Player, double Share, double Leaves)> Harmed { get; } = [];
    internal List<string> Told { get; } = [];

    internal bool Busy, Loads;
    public (Probe Found, WorldPosition At) Awaits(WorldPosition above, double down) => Loads ? (Probe.Later, default) : Ground(above, down);
    public (Probe Found, WorldPosition At) Ground(WorldPosition above, double down) => Loads ? (Probe.No, default) : Busy ? (Probe.Later, default) : (Probe.Yes, above with { Y = 0 });
    public Probe Clear(WorldPosition from, WorldPosition to) => Probe.Yes;
    public bool Water(WorldPosition at) => Wet;
    public LeapAnswer Leap(in ProwlOrder order) => LeapAnswer.Refused;
    public void Says(Call call) => Calls.Add(call);
    internal FakeFeeding? Feeding;
    internal List<WildVisitor> GotOn { get; } = [];
    public IFeeding Feeds(in WildVisitor who, MealLife how) => Feeding = new(who.Id);
    public bool Carries(EntityId player) => Meat;
    public void Harms(EntityId player, double share, double leaves) => Harmed.Add((player, share, leaves));
    public void Strikes(EntityId player, double share, double leaves) => Assert.Fail("its snap is no blow that a shield keeps off");
    public void Hushes(EntityId player, double seconds) { }
    public void Tells(EntityId player, StableReply line) => Told.Add(line.Key);
    public IDisposable? Lays(string effect, WorldPosition at, Quaternion turn, double within) => null;
    /// <summary>What lies there, and what it has in its mouth.</summary>
    internal List<(string Name, WorldPosition At)> There { get; } = [];
    internal List<string> InMouth { get; } = [];
    public IDisposable? Stands(string thing, WorldPosition at, Quaternion turn, double lingers)
    {
        There.Add((thing, at));
        return new Gone(There.Clear);
    }
    public IDisposable? Holds(string look)
    {
        InMouth.Add(look);
        return new Gone(InMouth.Clear);
    }
    private sealed class Gone(Action goes) : IDisposable
    {
        public void Dispose() => goes();
    }
    internal List<(string Cue, EntityId? At)> Played { get; } = [];
    public void Plays(string cue, EntityId? at) => Played.Add((cue, at));
    public bool GetsOn(WildVisitor who)
    {
        GotOn.Add(who);
        return true;
    }
    public bool Won(WildVisitor who) => throw new InvalidOperationException("this game doesn't win it by itself");
}

/// <summary>The crocodile without the game: it lies at the water, gets up for whoever comes, warns them, snaps and slides back.</summary>
public sealed class BaitMindTests : IDisposable
{
    private const double Dt = 1.0 / 30;
    private static readonly EntityId Ann = new(500);

    private readonly IDisposable _lives = WildCroc.Lives();
    private readonly FakeBait _game = new();
    private readonly BaitMind _croc;
    private WildVisitor _who = new(Ann, 5, new(0, 0, 30));
    private readonly List<WildVisitor> _others = [];
    private WorldPosition _at;
    private double _yaw;
    private WildStep _last;
    /// <summary>Metres ahead of its home a ledge in the bank holds it.</summary>
    private double _ledge = double.MaxValue;

    public BaitMindTests()
    {
        var mind = new WildMind(new WildHorseDeal(0, 0, 77, HorseGifts.Average, WildCroc.Coat));
        var walk = new WildWalk(mind.Mount);
        _croc = new BaitMind(Life, mind, () => walk, _game);
    }

    public void Dispose() => _lives.Dispose();

    private static BaitLife Life => WildCroc.Life.Baits!;
    private bool Shows(WildAct act) => _last.Shows == act.Id;

    private void Step()
    {
        _game.Feeding?.Step(Dt);
        _last = _croc.Step(Dt, _at, _yaw, [_who, .. _others])!.Value;
        var to = Flat.Of(_at).Along(_last.Way, _last.Speed * Dt);
        (_at, _yaw) = (new(to.X, 0, Math.Min(to.Z, _ledge)), _last.Yaw);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < (int)Math.Round(seconds / Dt); i++) Step();
    }

    private void Stands(double x, double z) => _who = _who with { At = new(x, 0, z) };

    [Fact]
    public void ItsFileSaysWhereItLivesAndWhatItDoes()
    {
        Assert.Empty(Mounts.Faults);
        var life = WildCroc.Life;
        Assert.Equal((1, 1), life.Herd);
        Assert.Equal((0, 0.35, 12, 2.5), (life.Waters!.Least, life.Waters.Most, life.Waters.Within, life.Waters.Deep));
        Assert.Equal(1, life.Likes(Biome.TallTrees));
        Assert.Equal(0, life.Likes(Biome.Grassland));
        Assert.Equal(1.33, life.Chance);     // four of the five pools of the whole map
        Assert.Equal((1714627847u, 3.0), (life.Waters.Tar!.Item, life.Waters.Tar.Home));
        Assert.False(life.Bucks);
        Assert.Same(life.Baits, life.Plays);
        Assert.Equal("croc-hiss", Mounts.Find(WildCroc.Key)!.Voice.CueOf(Call.Warns));
    }

    [Fact]
    public void ItLiesUntilSomebodyComes()
    {
        Run(10);
        Assert.Equal(Bait.Lies, _croc.Does);
        Assert.True(Shows(Life.Lies));
        Assert.Empty(_game.Calls);
        Stands(0, 14);
        Step();
        Step();
        Assert.Equal(Bait.Rises, _croc.Does);
        Assert.True(Shows(Life.Rises));
        Run(Life.Rises.Seconds + 1);
        Assert.Equal(Bait.Watches, _croc.Does);
        Run(20);
        Assert.Equal(Call.Warns, Assert.Single(_game.Calls));
        Assert.Empty(_game.Harmed);
    }

    /// <summary>In tar there is nothing to lie down on: it hangs there with only its eyes out, and comes up for whoever comes.</summary>
    [Fact]
    public void InTarItLurksInsteadOfLyingDown()
    {
        _game.Shore = new(default, WildCroc.Life) { InTar = true };
        _game.Wet = true;
        Run(5);
        Assert.Equal(Bait.Lies, _croc.Does);
        Assert.True(Shows(Life.Lurks!));
        Assert.Equal((WildCroc.Life.Waters!.Tar!.Low, true), (_last.Sinks, _last.Rests));
        Stands(0, 14);
        Step();
        Step();
        Assert.Equal(Bait.Rises, _croc.Does);
        Assert.True(Shows(Life.Lurks!));
        Run(Life.Rises.Seconds + 1);
        Assert.Equal(Bait.Watches, _croc.Does);
        Assert.Equal((HorseClips.IdOf(Legs.Tread), 0.0, true), (_last.Shows, _last.Sinks, _last.Rests));
        Stands(0, 90);
        for (var i = 0; i < 60 / Dt && _croc.Does != Bait.Lies; i++)
        {
            Step();
            Assert.False(Shows(Life.Lies) || Shows(Life.LiesDown) || Shows(Life.Rises));
        }
        Assert.Equal(Bait.Lies, _croc.Does);
    }

    [Fact]
    public void ItTurnsAfterWhoeverIsThereAndLiesDownWhenTheyGo()
    {
        Stands(14, 0);
        Run(6);
        Assert.InRange(Math.Abs(Handling.Off(90, _yaw)), 0, WildNumbers.LooksAside + 5);
        Stands(0, 25);
        Run(3.5);
        Assert.Equal(Bait.Watches, _croc.Does);
        Run(1.5);
        Assert.NotEqual(Bait.Watches, _croc.Does);
        Run(1);
        Assert.Equal(Bait.Lies, _croc.Does);
        // Whoever comes again is warned again.
        _game.Calls.Clear();
        Stands(Flat.Of(_at).Along(_yaw, 10).X, Flat.Of(_at).Along(_yaw, 10).Z);
        Run(4);
        Assert.Equal(Call.Warns, Assert.Single(_game.Calls));
    }

    [Fact]
    public void ItSnapsOnceAtWhoeverStandsBeforeItsSnoutWithoutMeatAndNeverKills()
    {
        Stands(0, Life.Snout + 2);
        var t = 0.0;
        for (; t < 3 && _croc.Does != Bait.Snaps; t += Dt) Step();
        Assert.Equal(Bait.Snaps, _croc.Does);
        Assert.True(Shows(Life.Snaps));
        Run(Life.Jaws - 2 * Dt);
        Assert.Empty(_game.Harmed);
        Run(1);
        Assert.Equal((Ann, 0.1, 0.1), Assert.Single(_game.Harmed));
        // And they are told what it takes.
        Assert.Equal("wild/no-food", Assert.Single(_game.Told));
        // Then a pause.
        Run(Life.Pause - 0.5);
        Assert.Single(_game.Harmed);
        Run(2);
        Assert.Equal(2, _game.Harmed.Count);
    }

    [Fact]
    public void WhoeverGetsAwayBeforeTheJawsCloseIsNotHarmed()
    {
        Stands(0, Life.Snout + 2);
        for (var t = 0.0; t < 3 && _croc.Does != Bait.Snaps; t += Dt) Step();
        Stands(0, Life.Snout + 6);
        Run(2);
        Assert.Empty(_game.Harmed);
    }

    [Fact]
    public void NoSnapAtWhoeverCarriesMeat()
    {
        _game.Meat = true;
        Stands(0, Life.Snout + 1);
        Run(8);
        Assert.Equal(Bait.Watches, _croc.Does);
        Assert.Empty(_game.Harmed);
        // It has seen the meat go within a moment.
        _game.Meat = false;
        Run(2);
        Assert.Single(_game.Harmed);
    }

    [Fact]
    public void ABlowSendsItBackIntoTheWaterForTheDay()
    {
        Stands(0, 10);
        Run(3);
        var was = _at;
        _croc.Hurt(5);
        var speeds = new List<double>();
        for (var i = 0; i < (int)Math.Round(Life.Slips.Seconds / Dt); i++)
        {
            Step();
            speeds.Add(_last.Speed);
        }
        Assert.True(_croc.GoneToday);
        Assert.Equal("wild/gone", Assert.Single(_game.Told));
        Assert.InRange(Flat.Of(was).To(Flat.Of(_at)), Life.Back - 0.05, Life.Back + 0.05);
        // Back, from them, and gently: no step in its speed.
        Assert.True(_at.Z < was.Z);
        // Three metres in a second, slowly at both ends: its speed changes by no more than such a curve has to in one step.
        Assert.All(speeds.Zip(speeds.Skip(1)), pair => Assert.InRange(Math.Abs(pair.Second - pair.First), 0, 0.65));
        Assert.Equal(0, speeds[0]);
        Run(Life.Swims + 0.5);
        Assert.True(_croc.Gone);
    }

    /// <summary>In tar nobody sees it vanish: it goes all the way under first.</summary>
    [Fact]
    public void ABlowSendsItUnderTheTarBeforeItIsGone()
    {
        var home = new Shore(default, WildCroc.Life) { InTar = true };
        (_game.Shore, _game.Wet) = (home, true);
        var bath = WildCroc.Life.Waters!.Tar!;
        var deep = new TarDepth(bath, 0.86);
        Stands(0, 10);
        Run(3);
        _croc.Hurt(5);
        for (var i = 0; i < 20 / Dt && !_croc.Gone; i++)
        {
            Step();
            deep.Step(Dt, true, _last.Sinks);
        }
        Assert.True(_croc.Gone);
        Assert.Equal(0.86 + bath.Under, deep.Depth, 1);
    }

    private (string Key, EntityId Reader)? Offer => _croc.Offer([_who, .. _others]);

    private void Until(Bait does, double within = 30)
    {
        for (var t = 0.0; t < within && _croc.Does != does; t += Dt) Step();
        Assert.Equal(does, _croc.Does);
    }

    /// <summary>Somebody with meat comes up to it and lays it down.</summary>
    private void Lays(double z = 7.5)
    {
        _game.Meat = true;
        Stands(0, z);
        Run(3);
        Assert.Equal(("prompt/lay-meat", Ann), Offer);
        _croc.Accepts(_who);
        Assert.Equal(Bait.Awaits, _croc.Does);
    }

    /// <summary>Metres of a place to its right and ahead of its middle.</summary>
    private (double Right, double Ahead) Before(Flat place)
    {
        var here = Flat.Of(_at);
        var (x, z) = (place.X - here.X, place.Z - here.Z);
        var (sin, cos) = Math.SinCos(_yaw * Math.PI / 180);
        return (x * cos - z * sin, x * sin + z * cos);
    }

    [Theory]
    [InlineData(7.5), InlineData(6.7), InlineData(8.5)]
    public void ItComesForTheMeatSoThatItLiesWhereItsClipsHaveIt(double z)
    {
        Lays(z);
        Until(Bait.Comes);
        var meal = _game.Feeding!;
        Assert.Equal(1, meal.Started);
        // It is laid .60 ahead of them and .08 to their right.
        var them = Flat.Of(_who.At);
        var toward = them.Toward(Flat.Of(meal.Began));
        var meat = them.Along(toward, 0.6).Along(toward + 90, 0.08);
        var from = _at;
        Assert.Empty(_game.Played);
        Run(2.7);
        Assert.Equal(from, _at);
        // It is heard as it comes down, once, and before them.
        Assert.Equal([("croc-meal", (EntityId?)Ann)], _game.Played);
        // And lies there from then on, until its jaws are shut on it.
        var lies = Assert.Single(_game.There);
        Assert.Equal(Life.Thing, lies.Name);
        Assert.InRange(Flat.Of(lies.At).To(meat), 0, 0.01);
        Until(Bait.Takes);
        Run(Life.Shuts - 0.1);
        Assert.Equal((1, 0), (_game.There.Count, _game.InMouth.Count));
        Run(0.2);
        Assert.Empty(_game.There);
        Assert.Equal([Life.Held.Look], _game.InMouth);
        var (right, ahead) = Before(meat);
        Assert.InRange(right, -0.6, -0.2);
        Assert.InRange(ahead, 3.5, 3.85);
        Assert.True(Shows(Life.Takes));
        Until(Bait.Eats);
        Assert.Single(_game.Played);
        // The step that goes over still shows the taking.
        Step();
        Assert.True(Shows(Life.Chews));
        Assert.Empty(_game.Harmed);
    }

    /// <summary>However near the edge of the tar the meat may be laid down, it comes out so far that somebody beside the root of its neck has firm ground: 1.5 m before its home there was tar all along it (end lab of 12-25,
    /// all-7), 2.3 m before it there wasn't. And nobody has to come so near for it that its jaws get them.</summary>
    [Fact]
    public void ItsMealIsFarEnoughFromTheTarAndFromItsJaws()
    {
        Lays(Life.From.Least + 0.05);
        Until(Bait.Eats);
        Assert.InRange(Flat.Of(_at).To(new Flat(0, 0)), 2.2, Life.Home);
        Assert.True(Life.From.Least > Life.Snout + Life.Reach);
    }

    /// <summary>A ledge in the bank held it .7 m short of the meat, and after twelve seconds it went back without a sign (end lab of 12-25, all-19): it takes the meat from there, facing them. Much farther off its jaws would
    /// shut on nothing, and it gives up as before.</summary>
    [Theory]
    [InlineData(0.7, true), InlineData(1.5, false)]
    public void HeldByALedgeItTakesTheMeatFromThereIfItIsNearEnough(double shortBy, bool eats)
    {
        Lays(7.9);
        Until(Bait.Comes);
        // Without the ledge it would end this far from them.
        const double ends = 4.27;
        _ledge = 7.9 - ends - shortBy;
        Run(2.8 + 12 + 0.5);
        if (eats) Assert.InRange(Math.Abs(Handling.Off(Flat.Of(_at).Toward(Flat.Of(_who.At)), _yaw)), 0, 12);
        Assert.Equal(eats ? Bait.Eats : Bait.Watches, _croc.Does);
        Assert.Equal(eats ? 1 : 0, _game.InMouth.Count);
        Assert.Empty(_game.There);
    }

    /// <summary>A hitch of half a second on its way up isn't the end of it: it goes on to where its clips have the meat.</summary>
    [Fact]
    public void AShortHitchDoesNotStopIt()
    {
        Lays(7.9);
        Until(Bait.Comes);
        _ledge = 2.9;
        while (_at.Z < 2.85) Step();
        Run(0.7);
        Assert.Equal(Bait.Comes, _croc.Does);
        _ledge = double.MaxValue;
        Until(Bait.Takes, 5);
        Assert.InRange(Flat.Of(_at).To(Flat.Of(_who.At)), 4.1, 4.45);
    }

    [Theory]
    [InlineData(0.1, 4), InlineData(1.0, 2)]
    public void TooLateAndItTossesTheLastOfItDownAndWantsAnother(double each, int rounds)
    {
        var mind = new WildMind(new WildHorseDeal(0, 0, 77, new HorseGifts(each, each, each, each, each, each), WildCroc.Coat));
        var walk = new WildWalk(mind.Mount);
        var croc = new BaitMind(Life, mind, () => walk, _game);
        Assert.Equal(rounds, Life.Rounds[(int)mind.Deal.Rarity]);
        _game.Meat = true;
        Stands(0, 7.5);
        for (var t = 0.0; t < 3; t += Dt) croc.Step(Dt, _at, _yaw, [_who]);
        croc.Accepts(_who);
        var eating = 0.0;
        for (var t = 0.0; t < 60 && croc.Does != Bait.Spits; t += Dt)
        {
            _game.Feeding!.Step(Dt);
            if (croc.Step(Dt, _at, _yaw, [_who]) is { } step)
            {
                var to = Flat.Of(_at).Along(step.Way, step.Speed * Dt);
                (_at, _yaw) = (new(to.X, 0, to.Z), step.Yaw);
            }
            if (croc.Does == Bait.Eats) eating += Dt;
        }
        Assert.InRange(eating, rounds * Life.Chews.Seconds - 0.1, rounds * Life.Chews.Seconds + 0.1);
        // It has it between its teeth all the while, and swallows it at the end.
        Assert.Single(_game.InMouth);
        for (var t = 0.0; t < Life.Swallows + 0.1; t += Dt) croc.Step(Dt, _at, _yaw, [_who]);
        Assert.Empty(_game.InMouth);
        for (var t = 0.0; t < Life.Spits.Seconds; t += Dt) croc.Step(Dt, _at, _yaw, [_who]);
        Assert.Equal(Bait.Watches, croc.Does);
    }

    [Fact]
    public void WhileItEatsWhoeverStandsAtItsSideGetsOn()
    {
        Lays();
        Until(Bait.Eats);
        // Before its snout there is no getting on.
        Assert.Null(Offer);
        var side = Flat.Of(_at).Along(_yaw + 90, 2);
        Stands(side.X, side.Z);
        Assert.Equal(("prompt/get-on", Ann), Offer);
        _croc.Accepts(_who);
        Assert.Equal(Bait.Ridden, _croc.Does);
        Assert.Single(_game.GotOn);
        // It drops it only when it takes them into the water (BaitRideTests).
        Assert.Single(_game.InMouth);
        _croc.Rode(WildRideEnd.Won, _who.Id);
        Assert.False(_croc.Plays);
        Assert.Empty(_game.InMouth);
    }

    /// <summary>It eats somebody's meat: nobody else gets on it meanwhile, however near they stand. Only when they have left it, or are dead, may anybody.</summary>
    [Fact]
    public void WhileItEatsOnlyWhoLaidTheMeatGetsOn()
    {
        Assert.Equal(0u, _croc.Keeps);
        Lays();
        Assert.Equal(5u, _croc.Keeps);
        Until(Bait.Eats);
        var (ben, side) = (new WildVisitor(new EntityId(501), 6, default), Flat.Of(_at).Along(_yaw + 90, 1.6));
        _others.Add(ben = ben with { At = new(side.X, 0, side.Z) });
        Step();
        Assert.Null(Offer);
        _croc.Accepts(ben);
        Assert.Equal(Bait.Eats, _croc.Does);
        side = Flat.Of(_at).Along(_yaw - 90, 2.2);
        Stands(side.X, side.Z);
        Assert.Equal(("prompt/get-on", Ann), Offer);
        _who = _who with { Up = false };
        Step();
        Assert.Equal(("prompt/get-on", ben.Entity), Offer);
        _croc.Accepts(ben);
        Assert.Equal((Bait.Ridden, 6u), (_croc.Does, _croc.Keeps));
    }

    /// <summary>Whoever laid the meat dies, leaves the server, goes away, is thrown off or lets it eat up: it is anybody's again, and Ben can begin.</summary>
    [Theory]
    [InlineData("dies", 1), InlineData("leaves", 1), InlineData("goes", 1), InlineData("thrown", 1), InlineData("stands", 40)]
    public void WhoLaidTheMeatDoesntKeepItForEver(string how, double within)
    {
        Lays();
        Until(Bait.Eats);
        Assert.Equal(5u, _croc.Keeps);
        switch (how)
        {
            case "dies": _who = _who with { Up = false }; break;
            case "leaves": _who = _who with { Id = 77, Entity = new(77), At = new(0, 0, 200) }; break;
            case "goes": Stands(0, 60); break;
            case "thrown":
                var side = Flat.Of(_at).Along(_yaw + 90, 2);
                Stands(side.X, side.Z);
                Step();
                _croc.Offer([_who]);
                _croc.Accepts(_who);
                Assert.Equal((Bait.Ridden, 5u), (_croc.Does, _croc.Keeps));
                _croc.Rode(WildRideEnd.Threw, 5);
                break;
        }
        for (var t = 0.0; t < within && _croc.Keeps != 0; t += Dt) Step();
        Assert.Equal(0u, _croc.Keeps);
        if (how != "stands") Stands(0, 200);
        var ben = new WildVisitor(new EntityId(501), 6, default);
        for (var t = 0.0; t < 90 && _croc.Does != Bait.Awaits; t += Dt)
        {
            var before = Flat.Of(_at).Along(_yaw, 7.5);
            _others.Clear();
            _others.Add(ben with { At = new(before.X, 0, before.Z) });
            if (how == "stands") Stands(0, 200);
            Step();
            if (_croc.Offer(_others) is { Key: "prompt/lay-meat" }) _croc.Accepts(_others[0]);
        }
        Assert.Equal((Bait.Awaits, 6u), (_croc.Does, _croc.Keeps));
    }

    /// <summary>The thing it lays there and the look in its mouth are defined, each with the game's own raw meat.</summary>
    [Fact]
    public void TheMeatIsAThingOfOurs()
    {
        var root = AssetAndProjectTests.RepoRoot;
        Assert.Contains($"\"{Life.Thing}\"", File.ReadAllText(Path.Combine(root, "content", "croc-meat.json")));
        Assert.Contains($"\"{Life.Held.Model}.iconModel\"", File.ReadAllText(Path.Combine(root, "content", "croc-meat.json")));
        var points = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "blocks", "croc.bodies.json")))!["bodies"]!.AsObject().Single().Value!;
        var point = points["attachmentPoints"]!.AsArray().Single(one => one!["name"]!.GetValue<string>() == Life.Held.Point)!;
        Assert.Equal("jaw", points["slots"]![point["slot"]!.GetValue<string>()]!.GetValue<string>());
    }

    [Fact]
    public void AGetOnThatCameToNothingLeavesItAtItsGame()
    {
        Lays();
        Until(Bait.Eats);
        var side = Flat.Of(_at).Along(_yaw - 90, 2);
        Stands(side.X, side.Z);
        _croc.Accepts(_who);
        // The game asked for a step again: nobody is on it.
        Step();
        Assert.NotEqual(Bait.Ridden, _croc.Does);
        Assert.True(_croc.Plays);
    }

    /// <summary>On the bank it walks, also in a step in which the game can't say what is under it, for want of time or because the land is still loading. It swam for each of those.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void AStepWithoutAnAnswerDoesntMakeItSwimOnTheBank(bool loads)
    {
        Lays();
        Until(Bait.Eats);
        var side = Flat.Of(_at).Along(_yaw + 90, 2);
        Stands(side.X, side.Z);
        _croc.Accepts(_who);
        _croc.Rode(WildRideEnd.Won, _who.Id);
        _at = new(8, 0, 9);
        Stands(0, 60);
        _croc.Looks(Dt, _at, _yaw, [_who]);
        var walked = 0;
        for (var i = 0; i < 150; i++)
        {
            (_game.Busy, _game.Loads) = (i % 3 == 1 && !loads, i % 3 == 1 && loads);
            Step();
            if (_last.Speed > 0.3) walked++;
            Assert.False(Shows(Life.Away), $"it swims after {i} steps");
        }
        Assert.InRange(walked, 60, 150);
    }

    [Fact]
    public void WonAndNotTakenItGoesHomeAndLiesAgain()
    {
        Lays();
        Until(Bait.Eats);
        var side = Flat.Of(_at).Along(_yaw + 90, 2);
        Stands(side.X, side.Z);
        _croc.Accepts(_who);
        _croc.Rode(WildRideEnd.Won, _who.Id);
        _at = new(8, 0, 9);
        Stands(0, 60);
        _croc.Looks(Dt, _at, _yaw, [_who]);
        Assert.True(_croc.Plays);
        Until(Bait.Lies, 60);
        Assert.InRange(Flat.Of(_at).To(new Flat(0, 0)), 0, WildNumbers.ArrivedWithin);
    }

    [Fact]
    public void OnlyWhoHasMeatAndStandsWhereItCanComeIsAsked()
    {
        _game.Meat = true;
        Stands(0, 7.5);
        Run(3);
        Assert.NotNull(Offer);
        Stands(0, 9);
        Assert.Null(Offer);
        Stands(0, 6);
        Assert.Null(Offer);
        _game.Wet = true;
        Stands(0, 7.5);
        Assert.Null(Offer);
        _game.Wet = false;
        _game.Meat = false;
        Run(Life.Forgets.After);
        Assert.NotEqual("prompt/lay-meat", Offer?.Key);
    }

    [Fact]
    public void ABlowWhileItComesEndsTheMealAndItGoes()
    {
        Lays();
        Until(Bait.Comes);
        _croc.Hurt(5);
        Step();
        Assert.Equal(Bait.Slides, _croc.Does);
        Assert.Equal(1, _game.Feeding!.Ended);
        Assert.True(_croc.GoneToday);
    }

    [Fact]
    public void AFaultInItIsSaid()
    {
        using var _ = WildCroc.Lives(herds => herds["baits"]!["snap"]!["leaves"] = 0);
        Assert.Contains("leaves", Assert.Single(Mounts.Faults));
    }

    /// <summary>Accepts uses the current visitor handed to it, not a visitor remembered from an earlier prompt check.</summary>
    [Fact]
    public void AcceptsUsesTheCurrentVisitorRatherThanAnEarlierOffer()
    {
        _game.Meat = true;
        Stands(0, 7.5);
        Run(3);
        Assert.Equal(("prompt/lay-meat", Ann), Offer);
        // Moved out of range, or another character in that slot: the earlier offer must not stand in for who pressed now.
        _croc.Accepts(_who with { At = new(0, 0, 12) });
        _croc.Accepts(_who with { Id = 99, At = new(0, 0, 12) });
        Assert.Equal(Bait.Watches, _croc.Does);
        Assert.Null(_game.Feeding);
        // And once it eats, stepping to its side accepts without needing another Offer to overwrite the lay-meat offer.
        Lays();
        Until(Bait.Eats);
        var side = Flat.Of(_at).Along(_yaw + 90, 2);
        Stands(side.X, side.Z);
        _croc.Accepts(_who);
        Assert.Equal(Bait.Ridden, _croc.Does);
        Assert.Single(_game.GotOn);
    }
}
