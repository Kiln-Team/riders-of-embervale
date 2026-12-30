// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The snow leopard in the herds (src/Wild/Hunter/WildHerds.Hunt.cs): her tracks, the hunt for whoever follows them, and the meat once she has had enough.</summary>
public sealed class HunterHerdTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    private static readonly EntityId Ann = new(16);

    private readonly IDisposable _lives = Mounts.With(WildCat.Key, Voiced());
    private readonly FakeWild _wild = new();
    private readonly HerdPlan _plan = (from x in Enumerable.Range(2, 3) from z in Enumerable.Range(2, 3) select HerdPlan.Of(5, new(x, z, "leopard"))).MinBy(plan => plan.Luck)!;
    private readonly Flat _home;
    private readonly WildHerds _herds;
    private ulong _step;
    /// <summary>The way Ann looks, in degrees.</summary>
    private double _looks = 90;

    public HunterHerdTests()
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        for (var x = 0; x < 7; x++)
            for (var z = 0; z < 7; z++)
            {
                foreach (var mount in Mounts.All)
                    if (mount.Wild is { } life) _wild.Notes.Nothing(new(x, z, life.Map), 1);
            }
        _home = _plan.Spots().First();
        _wild.Notes.Found(_plan.Square, new(_home.X, 0, _home.Z), 1, 1);
        _herds = new WildHerds(_wild, _wild.World, null!);
        _wild.World.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
    }

    public void Dispose() => _lives.Dispose();

    /// <summary>Her file with the two calls of the hunt from the draft: the file itself has them only once it is made again.</summary>
    private static string Voiced()
    {
        var mine = (JsonObject)JsonNode.Parse(WildCat.Text())!;
        var draft = JsonNode.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "mounts", "drafts", $"{WildCat.Key}.code.json")))!["sounds"]!;
        foreach (var call in (string[])["warns", "purrs"]) mine["sounds"]![call] = draft[call]!.DeepClone();
        return mine.ToJsonString();
    }

    private HunterLife Life => _plan.Life.Hunts!;
    private LiveHerd Herd => _herds.Herds.Single();
    private HerdHorse Cat => Herd.Horses[0];
    private HunterMind Mind => (HunterMind)Cat.Play!;
    private bool Is(Prowl does) => _herds.Herds.Count == 1 && Cat.Play is HunterMind mind && mind.Does == does;
    private IReadOnlyList<Print> Line => HunterTracks.Line(Life, _home, _plan.Seed, _wild.Notes.Record.Day);
    private FakeWild.Laid[] Strides => [.. _wild.Prints.Where(print => print.Effect == "leopard-tracks")];
    private Flat Her => Flat.Of(_wild.World.Places[Cat.Body]);
    private Flat She => Flat.Of(_wild.Players[Ann].At);

    private void Put(Flat at, bool away = false, bool sneaks = false)
    {
        var (sin, cos) = Math.SinCos(_looks * Math.PI / 180);
        _wild.Players[Ann] = new WildVisitor(Ann, Ann.Value, new(at.X, 0, at.Z), Sneaks: sneaks, Looks: new((float)sin, 0, (float)cos), Away: away);
        _wild.World.Places[Ann] = new(at.X, 0, at.Z);
    }

    private bool Until(Func<bool> done, double most, Action? each = null, double step = Dt)
    {
        for (var t = 0.0; t < most && !done(); t += step)
        {
            each?.Invoke();
            (_wild.World.Asked, _wild.Looked) = (false, 0);
            _herds.Tick(new SaddleTick(++_step, step));
            _wild.Obey(step);
            _wild.World.StepMoves();
            _wild.World.SeatAll();
        }
        return done();
    }

    private void Run(double seconds) => Until(() => false, seconds);

    /// <summary>She goes to where the tracks end, and the leopard comes.</summary>
    private void FollowsTheTracks()
    {
        Put(Line[^1].At);
        Assert.True(Until(() => _wild.Bodies.Count == 1, 10), "nobody came");
        Run(Dt);
    }

    /// <summary>Somebody sprints along her tracks to their end. She comes at a run then, from nearer than behind somebody who follows them step by step, and has them before they are far.</summary>
    [Fact]
    public void WhoSprintsToTheEndOfHerTracksHasHerAtTheirHeels()
    {
        var end = Line[^1].At;
        _looks = _home.Toward(end);
        var at = end.Along(_looks + 180, 60);
        void Sprints() => Put(at = at.Along(_looks, 8 * Dt));
        Assert.True(Until(() => _wild.Bodies.Count == 1, 20, Sprints), "nobody came");
        Assert.InRange(Her.To(She), Life.BehindRunner.Least - 0.5, Life.BehindRunner.Most + 1);
        Assert.True(Until(() => _wild.Harmed.Count > 0, 5.5, Sprints), $"she doesn't catch them: {Mind.Does}, {Her.To(She):0.0} m off");
        Assert.Contains(_wild.Sounds, s => s.Cue == "leopard-warns");
    }

    /// <summary>Whoever runs from her falls on their face where their own run takes them: put to their place in the picture in one step, they hopped out from under her paws. Whoever faces another way is turned, where they are.</summary>
    [Theory]
    [InlineData(0, false), InlineData(15, false), InlineData(45, true)]
    public void WhoRunsFromHerIsStruckWhereTheyAreAndNotPutAheadOfHerPaws(double aslant, bool turned)
    {
        var end = Line[^1].At;
        _looks = _home.Toward(end);
        var at = end.Along(_looks + 180, 60);
        void Sprints()
        {
            Put(at = at.Along(_looks, 8 * Dt));
            _wild.Players[Ann] = _wild.Players[Ann] with { Faces = _looks + aslant };
        }
        Assert.True(Until(() => _wild.OnFoot.Count > 0, 30, Sprints), "she doesn't strike them down");
        Assert.EndsWith("player_thrown", Assert.Single(_wild.OnFoot).Pose);
        Assert.Equal(turned ? 1 : 0, _wild.Aside.Count);
        Assert.All(_wild.Aside, put => Assert.InRange(Flat.Of(put.At).To(at), 0, 0.01));
    }

    /// <summary>Her paws are on the back of whoever runs from her as they begin to fall, and for a moment after: braking at once, she came down short of them, and they fell by themselves.</summary>
    [Fact]
    public void HerPawsStayOnTheBackOfWhoRunsFromHer()
    {
        const double step = 1 / 60.0;
        _wild.Moves = step;
        var end = Line[^1].At;
        _looks = _home.Toward(end);
        var at = end.Along(_looks + 180, 60);
        void Sprints(double share)
        {
            Put(at = at.Along(_looks, 8 * share * step));
            _wild.Players[Ann] = _wild.Players[Ann] with { Faces = _looks };
        }
        Assert.True(Until(() => _wild.OnFoot.Count > 0, 30, () => Sprints(1), step), "she doesn't strike them down");
        // Step by step from the blow on, both measured: how far apart the two places are when her paws just touch their back (in the two clips), and how much of their run they still have (on a server).
        (double Apart, double Runs)[] touch = [(2.37, 0), (2.28, 0.75), (2.16, 0.55), (2.06, 0.38), (2.00, 0.26), (1.92, 0.21)];
        List<double> gaps = [];
        foreach (var (apart, still) in touch)
        {
            if (still > 0) Until(() => false, step / 2, () => Sprints(still), step);
            gaps.Add(Her.To(She) - apart);
        }
        Assert.True(gaps.All(gap => gap is > -0.12 and < 0.12), $"her paws are off their back, metres: {string.Join(", ", gaps.Select(gap => $"{gap:+0.00;-0.00}"))}");
    }

    /// <summary>Waits for the leap, and steps aside while it is in the air.</summary>
    private void Dodges()
    {
        Assert.True(Until(() => Is(Prowl.Leaps), 60), $"no leap: {Mind.Does}, {Her.To(She):0.0} m off");
        Put(She.Along(Her.Toward(She) + 90, 1.5));
        Assert.True(Until(() => !Is(Prowl.Leaps) && !Is(Prowl.Lands), 5));
    }

    private void SitsDown()
    {
        FollowsTheTracks();
        for (var i = 0; i < 3; i++) Dodges();
        Assert.True(Until(() => !Cat.Plays, 40), $"she doesn't sit: {Mind.Does}, {Her.To(She):0.0} m off");
        Run(0.5);
    }

    /// <summary>Sneaks up to her until so far from her: whoever comes upright frightens her as they do a horse.</summary>
    private void WalksUp(double metres) =>
        Assert.True(Until(() => Math.Abs(She.To(Her) - metres) < 0.02, 30, () =>
        {
            var far = She.To(Her);
            _looks = She.Toward(Her);
            Put(She.Along(She.Toward(Her), Math.Clamp(far - metres, -Dt, Dt)), sneaks: true);
        }), $"{She.To(Her):0.00} m off, {Cat.Mind.Mood}, {Cat.Mind.Act?.Name}, fear {Cat.Mind.Fear:0.00}, trust {Cat.Bond.Trust:0.00}");

    [Fact]
    public void ItsTracksShowToWhoIsNearAndNoBodyComes()
    {
        Put(Line[0].At);
        Run(4);
        Assert.Empty(_wild.Bodies);
        var strides = Strides;
        Assert.InRange(strides.Length, 10, 60);
        // Breath and glints hang over one in a few.
        Assert.InRange(_wild.Prints.Count - strides.Length, strides.Length / 4, strides.Length / 2);
        Assert.All(_wild.Prints, print =>
        {
            Assert.Contains(print.Effect, (string[])["leopard-tracks", "leopard-cold"]);
            Assert.InRange(Flat.Of(print.At).To(She), 0, Life.SeenWithin);
            Assert.InRange(print.Numbers![4], 0, 1);
        });
        var hunt = Herd.Hunt!;
        var told = Assert.Single(_wild.Infos, line => line.StartsWith("Tracks of a wild leopard", StringComparison.Ordinal));
        Assert.Contains($"{hunt.Line.Count} of {hunt.Line.Count} strides lie on the ground, from (", told, StringComparison.Ordinal);
        Assert.Contains($"{strides.Length} show to 1 player(s)", told, StringComparison.Ordinal);
        Put(_home.Along(0, 400));
        Run(2);
        Assert.Empty(_wild.Prints);
        Assert.Empty(_herds.Herds);
    }

    /// <summary>On a slope each of them lies on it, also where the game had to be asked twice for it: they stay as they are for the day.</summary>
    [Fact]
    public void HerTracksLieOnTheSlopeHoweverOftenItHasToBeAsked()
    {
        Put(Line[0].At);
        Assert.True(Until(() => _herds.Herds.Count == 1 && Herd.Hunt!.Line.Count > 0, 5));
        var (hunt, asked) = (Herd.Hunt!, 0);
        _wild.World.GroundAt = above => ++asked % 5 == 0 ? (Probe.Later, default) : (Probe.Yes, above with { Y = 0.2 * (above.X - _home.X) });
        hunt.Takes(hunt.Day, hunt.Line, 0.2 * (hunt.Line[^1].At.X - _home.X));
        Assert.True(Until(() => hunt.Ground.Count == hunt.Line.Count, 10), $"{hunt.Ground.Count} of {hunt.Line.Count}");
        Assert.All(hunt.Ground, print =>
        {
            Assert.NotNull(print);
            var over = Vector3.Transform(Vector3.UnitY, print.Value.Turn);
            Assert.InRange(Math.Atan2(-over.X, over.Y), Math.Atan(0.2) - 0.02, Math.Atan(0.2) + 0.02);
            // An even slope: every print lies in the plane of its stride.
            Assert.All(print.Value.Numbers.Take(4), number => Assert.InRange(number, -0.01f, 0.01f));
        });
    }

    /// <summary>The land is still loading as somebody comes near: every stride there was left out for the whole day, and the line had holes. Only what nobody ever says anything about is left out in the end.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void HerTracksWaitForTheLandToLoad(bool never)
    {
        Put(Line[0].At);
        Assert.True(Until(() => _herds.Herds.Count == 1 && Herd.Hunt!.Line.Count > 0, 5));
        var (hunt, loads) = (Herd.Hunt!, true);
        hunt.Takes(hunt.Day, hunt.Line, 0);
        var hole = hunt.Line[^20].At;
        _wild.Unloaded = at => loads && (!never || Flat.Of(at).To(hole) < 0.05);
        Run(1);
        if (!never) loads = false;
        Assert.True(Until(() => hunt.Ground.Count == hunt.Line.Count, 20), $"{hunt.Ground.Count} of {hunt.Line.Count}");
        Assert.Equal(never ? 1 : 0, hunt.Ground.Count(print => print is null));
        if (!never) return;
        Run(1);
        Assert.Contains("(1 where the land isn't loaded yet)", _wild.Infos[^1], StringComparison.Ordinal);
        // It is there after all: nothing is left out for the whole day.
        loads = false;
        Assert.True(Until(() => hunt.Ground.TrueForAll(print => print is not null), 5));
        Assert.Equal(0, hunt.Out(LeftOut.Unloaded));
    }

    /// <summary>A line goes over a cliff, through water and up a wall. What lies behind the cliff isn't lost with it, and the log says what was left out.</summary>
    [Fact]
    public void ACliffTakesNothingOfTheLineAndTheLogSaysWhatIsMissing()
    {
        Put(Line[0].At);
        Assert.True(Until(() => _herds.Herds.Count == 1 && Herd.Hunt!.Line.Count > 0, 5));
        var hunt = Herd.Hunt!;
        double Along(Flat at) => _home.To(at);
        var (edge, wet, wall) = (Along(hunt.Line[^12].At) + 0.8, Along(hunt.Line[^4].At), Along(hunt.Line[^8].At));
        double Y(Flat at) => Along(at) > edge ? -25 : Math.Abs(Along(at) - wall) < 0.7 ? 1.6 * (Along(at) - wall) : 0;
        _wild.World.GroundAt = above => Y(Flat.Of(above)) is var y && y < above.Y ? (Probe.Yes, above with { Y = y }) : (Probe.No, default);
        _wild.Land = at => (Probe.Yes, new(at.X, Y(at), at.Z), true);
        _wild.World.Water = at => Math.Abs(Along(Flat.Of(at)) - wet) < 0.4;
        hunt.Takes(hunt.Day, hunt.Line, 0);
        Assert.True(Until(() => hunt.Told, 10));
        Assert.True(hunt.Laid >= hunt.Line.Count - 4, hunt.Says());
        Assert.Equal((0, 1), (hunt.Out(LeftOut.NoGround), hunt.Out(LeftOut.Water)));
        Assert.InRange(hunt.Out(LeftOut.Steep), 1, 3);
        Assert.Contains("1 in water or tar", _wild.Infos[^1], StringComparison.Ordinal);
        Assert.Contains("too steep", _wild.Infos[^1], StringComparison.Ordinal);
        Assert.InRange(hunt.Ground[^1]!.Value.At.Y, -25, -24.9);
    }

    [Fact]
    public void ALineThatLiesNowhereIsInTheLogWithTheReason()
    {
        Put(Line[0].At);
        Assert.True(Until(() => _herds.Herds.Count == 1 && Herd.Hunt!.Line.Count > 0, 5));
        var hunt = Herd.Hunt!;
        _wild.World.Water = _ => true;
        hunt.Takes(hunt.Day, hunt.Line, 0);
        Assert.True(Until(() => hunt.Told, 10));
        Assert.Contains($"none of its {hunt.Line.Count} strides could be laid ({hunt.Line.Count} in water or tar)", _wild.Infos[^1], StringComparison.Ordinal);
        Assert.Contains("nobody is near enough", _wild.Infos[^1], StringComparison.Ordinal);
        Assert.Empty(_wild.Prints);
    }

    /// <summary>A second player comes: they get the tracks as well, and for the first one the line is there in every step.</summary>
    [Fact]
    public void TheLineDoesNotBlinkWhenSomebodyElseComes()
    {
        Put(Line[0].At);
        Run(4);
        var (strides, least, first) = (Strides.Length, int.MaxValue, Strides[0]);
        EntityId bob = new(17);
        _wild.Players[bob] = new WildVisitor(bob, bob.Value, new(Line[0].At.X, 0, Line[0].At.Z), Sneaks: false, Looks: new(1, 0, 0), Away: false);
        Until(() => false, 2, () => least = Math.Min(least, Strides.Length));
        Assert.InRange(least, strides, 2 * strides);
        Assert.Equal(strides, Strides.Length);
        Assert.DoesNotContain(first, Strides);
    }

    /// <summary>One player holds the end of the line while another approaches from the far start and walks along it: each print is relayed again when the second player comes within range of it, without blinking for the first.</summary>
    [Fact]
    public void ASecondPlayerFollowingTheLineGetsTheEndWithoutTheFirstOneLeaving()
    {
        var (start, end) = (Line[0].At, Line[^1].At);
        Put(end, away: true);
        Assert.True(Until(() => _herds.Herds.Count == 1 && Herd.Hunt!.Whole && Strides.Any(p => Flat.Of(p.At).To(end) < 0.1), 10));
        Run(1);
        Assert.Contains(Strides, p => Flat.Of(p.At).To(end) < 0.1 && p.Reached(Ann.Value));

        EntityId bob = new(17);
        void PutBob(Flat at, double y = 0) => _wild.Players[bob] = new WildVisitor(bob, bob.Value, new(at.X, y, at.Z), Looks: new(1, 0, 0), Away: true);
        var approach = start.Along(end.Toward(start), Life.SeenWithin - 5);
        Assert.InRange(approach.To(start), 0, Life.SeenWithin);
        Assert.True(approach.To(end) > Life.SeenWithin + 10);

        PutBob(approach);
        Run(1.5);
        Assert.Contains(Strides, p => Flat.Of(p.At).To(start) < 0.1 && p.Reached(bob.Value));
        Assert.DoesNotContain(Strides, p => Flat.Of(p.At).To(end) < 0.1 && p.Reached(bob.Value));

        var (at, kept) = (approach, true);
        Assert.True(Until(() => at.To(end) < 0.1, 30, () =>
        {
            var step = Math.Min(6 * Dt, at.To(end));
            if (step > 0) at = at.Along(at.Toward(end), step);
            PutBob(at);
            kept &= Strides.Any(p => Flat.Of(p.At).To(end) < 0.1 && p.Reached(Ann.Value));
        }));
        Run(1.5);
        Assert.True(kept, "the first player saw the end blink out");
        var shown = Herd.Hunt!.Ground.OfType<Stride>().Where(s => s.At.DistanceTo(_wild.Players[bob].At) <= Life.SeenWithin).ToArray();
        Assert.NotEmpty(shown);
        Assert.All(shown, stride => Assert.Contains(Strides, p => p.At == stride.At && p.Reached(bob.Value) && p.Reached(Ann.Value)));
        Assert.Contains(_wild.Prints, p => p.Effect == "leopard-cold" && Flat.Of(p.At).To(end) < 0.1 && p.Reached(bob.Value));
        Assert.Equal(shown.Length, Strides.Length);

        var before = Strides.Single(p => Flat.Of(p.At).To(end) < 0.1);
        _wild.Players.Remove(bob);
        Run(1);
        PutBob(end);
        Run(1.5);
        var after = Strides.Single(p => Flat.Of(p.At).To(end) < 0.1);
        Assert.NotSame(before, after);
        Assert.True(after.Reached(bob.Value) && after.Reached(Ann.Value));
    }

    /// <summary>A player high above active prints (within flat range, beyond 3D relay range) still gets them once they climb down within range.</summary>
    [Fact]
    public void APlayerDescendingFromHighAboveGetsActivePrints()
    {
        var end = Line[^1].At;
        Put(end, away: true);
        Assert.True(Until(() => _herds.Herds.Count == 1 && Herd.Hunt!.Whole && Strides.Any(p => Flat.Of(p.At).To(end) < 0.1), 10));
        Run(1);

        EntityId bob = new(17);
        var ledge = end.Along(0, Life.SeenWithin - 5);
        _wild.Players[bob] = new WildVisitor(bob, bob.Value, new(ledge.X, 40, ledge.Z), Looks: new(1, 0, 0), Away: true);
        Run(1.5);
        Assert.DoesNotContain(Strides, p => Flat.Of(p.At).To(end) < 0.1 && p.Reached(bob.Value));

        _wild.Players[bob] = new WildVisitor(bob, bob.Value, new(end.X, 0, end.Z), Looks: new(1, 0, 0), Away: true);
        Run(1.5);
        Assert.Contains(Strides, p => Flat.Of(p.At).To(end) < 0.1 && p.Reached(bob.Value));
    }

    /// <summary>/horse herd leopard on level ground, on a hillside, under high mountains and between lakes: the line begins before whoever asked, near enough to be seen, and the answer says where.</summary>
    [Theory]
    [InlineData("level", 0), InlineData("level", 135), InlineData("slope", 0), InlineData("slope", 90), InlineData("slope", 270), InlineData("lake", 0), InlineData("cliff", 180), InlineData("late", 45), InlineData("mountain", 60), InlineData("shore", 0), InlineData("steep", 0), InlineData("steep", 90)]
    public void AnAdminSeesWhereTheTracksBegin(string land, double yaw)
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Flat here = new(5000, 5000);
        double Y(Flat at) => land switch { "slope" => 0.3 * (at.Z - here.Z) + 2 * Math.Sin(at.X / 9), "cliff" => at.Z < here.Z - 45 ? 30 : 0, "steep" => 0.6 * (at.Z - here.Z), "mountain" => Math.Clamp((at.To(here) - 12) * 0.9, 0, 45), _ => 0 };
        _wild.World.GroundAt = above => Y(Flat.Of(above)) is var y && y < above.Y ? (Probe.Yes, above with { Y = y }) : (Probe.No, default);
        _wild.Land = at => (Probe.Yes, new(at.X, Y(at), at.Z), true);
        // Straight ahead is a lake.
        if (land == "lake") _wild.World.Water = at => at.Z > here.Z + 30 && Math.Abs(at.X - here.X) < 25;
        // All that is before them is a lake: only behind them is land.
        if (land == "shore") _wild.World.Water = at => at.Z > here.Z - 10 && Flat.Of(at).To(here) > 16;
        var loads = land == "late";
        _wild.Loads = at => loads && at.To(here) > 40;
        _wild.Unloaded = at => loads && Flat.Of(at).To(here) > 40;
        _looks = yaw;
        Put(here);
        Run(1);
        // Her body looks the other way: she stood still and turned only the camera.
        var answer = _herds.Visit(Ann, yaw + 180, Mounts.Find(WildCat.Key));
        Run(1);
        loads = false;
        Assert.True(Until(() => answer.IsCompleted, 30));
        Assert.Equal((true, "admin/herd-tracks"), (answer.Result.Ok, answer.Result.Key));
        var hunt = Assert.Single(_herds.Freed).Hunt!;
        Assert.True(hunt.Laid >= 0.6 * hunt.Line.Count, hunt.Says());
        Assert.True(here.To(hunt.Line[^1].At) > Life.BeginsWithin, "she would come at once");
        Run(1);
        var nearest = Strides.MinBy(print => Flat.Of(print.At).To(here))!;
        // From behind them it comes past them.
        Assert.InRange(Flat.Of(nearest.At).To(here), land == "shore" ? 0 : 3, 25);
        var (metres, way) = (Assert.IsType<int>(answer.Result.Args[0]), Assert.IsType<TextKey>(answer.Result.Args[1]));
        Assert.InRange(metres, 3, 25);
        var told = Strides.MinBy(print => Math.Abs(Flat.Of(print.At).To(here) - metres))!;
        Assert.InRange(Math.Abs(Flat.Of(told.At).To(here) - metres), 0, 1);
        Assert.StartsWith("trap/", way.Key, StringComparison.Ordinal);
        if (land == "level") Assert.InRange(Math.Abs(Handling.Off(here.Toward(Flat.Of(nearest.At)), yaw)), 0, 50);
        Assert.Contains($" {metres} m ", answer.Result.For(Ann), StringComparison.Ordinal);
        Assert.DoesNotContain("{", answer.Result.For(Ann), StringComparison.Ordinal);
        Assert.Contains(_wild.Infos, line => line.Contains("asked for by a player: ", StringComparison.Ordinal) && line.Contains("show to 1 player(s)", StringComparison.Ordinal));
    }

    [Fact]
    public void WhereThereIsNoPlaceForTheTracksTheLogSaysWhy()
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        _wild.World.Water = _ => true;
        Put(new(5000, 5000));
        Run(1);
        var answer = _herds.Visit(Ann, 0, Mounts.Find(WildCat.Key));
        Assert.True(Until(() => answer.IsCompleted, 10));
        Assert.Equal((false, "admin/herd-no-tracks"), (answer.Result.Ok, answer.Result.Key));
        Assert.Empty(_herds.Freed);
        Assert.Contains("no place for them. 0 lines were tried; of the other spots 0 weren't loaded, 44 were water or without ground, 0 uneven", Assert.Single(_wild.Infos), StringComparison.Ordinal);
    }

    /// <summary>By a valley full of shroud, and with a strip of it before the only homes there are ahead: neither her home nor the way there lies in it, also where the game says so only after a while. Before, four lines of five led into deadly shroud.</summary>
    [Theory]
    [InlineData("valley", 0), InlineData("valley", 60), InlineData("strip", 0), InlineData("strip", 200), InlineData("late", 0), InlineData("late", 120), InlineData("steep strip", 0)]
    public void AnAdminsTracksLeadNobodyIntoTheShroud(string land, double yaw)
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Flat here = new(5000, 5000);
        double Ahead(Flat at) => Math.Cos((here.Toward(at) - yaw) * Math.PI / 180) * here.To(at);
        // On a mountain no spot is level: the next uneven one has its turn.
        double Y(Flat at) => land == "steep strip" ? 0.6 * (at.Z - here.Z) : 0;
        _wild.World.GroundAt = above => Y(Flat.Of(above)) is var y && y < above.Y ? (Probe.Yes, above with { Y = y }) : (Probe.No, default);
        _wild.Land = at => (Probe.Yes, new(at.X, Y(at), at.Z), true);
        bool Shroud(Flat at) => land.EndsWith("strip", StringComparison.Ordinal) ? Ahead(at) > 10 && here.To(at) is > 28 and < 57.5 : Ahead(at) > 20;
        var known = land != "late";
        _wild.Fog = at => !known ? Probe.Later : Shroud(at) ? Probe.Yes : Probe.No;
        _looks = yaw;
        Put(here);
        Run(1);
        var answer = _herds.Visit(Ann, yaw, Mounts.Find(WildCat.Key));
        Run(1);
        known = true;
        Assert.True(Until(() => answer.IsCompleted, 30));
        Assert.Equal((true, "admin/herd-tracks"), (answer.Result.Ok, answer.Result.Key));
        var herd = Assert.Single(_herds.Freed);
        var line = herd.Hunt!.Line;
        Assert.All((Flat[])[Flat.Of(herd.Home), line[^1].At, line[line.Count / 2].At], at => Assert.False(Shroud(at), $"{Ahead(at):0} m ahead, {here.To(at):0} m off"));
    }

    /// <summary>Shroud all round: they hear that there is no place, in time, and the log says why. Where nobody can say anything about it, it keeps nobody from trying her out.</summary>
    [Theory]
    [InlineData(true), InlineData(false)]
    public void WhereAllIsShroudAnAdminHearsThatThereIsNoPlace(bool known)
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Flat here = new(5000, 5000);
        // Her home is free of it at first: only the lines lead into it.
        _wild.Fog = at => !known ? Probe.Later : here.To(at) < 57.5 ? Probe.Yes : Probe.No;
        Put(here);
        Run(1);
        var answer = _herds.Visit(Ann, 90, Mounts.Find(WildCat.Key));
        Assert.True(Until(() => answer.IsCompleted, 30), "they never hear of it");
        Assert.Equal((!known, known ? "admin/herd-no-tracks" : "admin/herd-tracks"), (answer.Result.Ok, answer.Result.Key));
        Assert.Equal(known ? 0 : 1, _herds.Freed.Count);
        if (!known) return;
        Assert.Contains("44 in the shroud or with tracks that led into it", Assert.Single(_wild.Infos), StringComparison.Ordinal);
        _wild.Fog = _ => Probe.Yes;
        answer = _herds.Visit(Ann, 90, Mounts.Find(WildCat.Key));
        Assert.True(Until(() => answer.IsCompleted, 5));
        Assert.Equal("admin/herd-no-tracks", answer.Result.Key);
    }

    /// <summary>/horse herd leopard: her tracks lie there, she hunts whoever is at their end, and the world's book knows nothing of it, also when she has gone for good.</summary>
    [Fact]
    public void AnAdminsLeopardIsHerTracksAndHunts()
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Put(new(5000, 5000));
        Run(1);
        var answer = _herds.Visit(Ann, 90, Mounts.Find(WildCat.Key));
        Assert.True(Until(() => answer.IsCompleted, WildNumbers.VisitWaits + 2));
        Assert.Equal((true, "admin/herd-tracks"), (answer.Result.Ok, answer.Result.Key));
        var herd = Assert.Single(_herds.Freed);
        var cat = Assert.Single(herd.Horses);
        Run(1);
        Assert.NotEmpty(_wild.Prints);
        Assert.True(cat.Body.IsNone);
        Put(herd.Hunt!.Line[^1].At);
        Assert.True(Until(() => !cat.Body.IsNone && cat.Plays, 10), "she doesn't come");
        Put(Flat.Of(herd.Home).Along(0, 400));
        Run(3 + Life.LosesAfter);
        Assert.Empty(_herds.Freed);
        Assert.Empty(_wild.Prints);
        Assert.Empty(_wild.Bodies);
        Assert.False(_wild.Notes.IsAway(herd.Plan.Square));
    }

    [Fact]
    public void WhereTheTracksCantBeShownSheStillHunts()
    {
        _wild.HasPrints = false;
        FollowsTheTracks();
        Assert.Single(_wild.Bodies);
        Assert.Single(_wild.World.Warnings);
    }

    /// <summary>All round them, ten metres off, the ground is a wall, so from no place she could walk to them. Every look finds that out only at the end of the way: all of it in one step was 35 questions, of 64 that all animals together have.</summary>
    [Fact]
    public void LookingForAPlaceTakesFewQuestionsInOneStepAndSheComesInTheEnd()
    {
        Put(Line[^1].At.Along(180, 45));
        Run(5);
        var at = Line[^1].At;
        _wild.World.GroundAt = above => (Probe.Yes, above with { Y = Flat.Of(above).To(at) is > 9 and < 11 ? 6 : 0 });
        Put(at);
        var (before, most) = (_wild.Looks, 0);
        void Counts() => (before, most) = (_wild.Looks, Math.Max(most, _wild.Looks - before));
        Assert.True(Until(() => _wild.Bodies.Count == 1, 15, Counts), "nobody came");
        Counts();
        Assert.InRange(most, 9, 20);
    }

    [Fact]
    public void SheComesBehindThemAndHasNoPromptWhileSheHunts()
    {
        FollowsTheTracks();
        Assert.InRange(Her.To(She), Life.Behind.Least - 1, Life.Behind.Most);
        Assert.True(Her.X < She.X, "she came before their eyes");
        Assert.True(Cat.Plays);
        Assert.Null(_herds.SeenBy(Ann));
        Assert.True(Until(() => _wild.Sounds.Count > 0, 20));
        Assert.Equal((Cat.Body, "leopard-warns"), Assert.Single(_wild.Sounds));
        Assert.Empty(_wild.Prompts);
        Assert.Contains(Cat.Body, _wild.Guarded);
    }

    [Fact]
    public void HerLeapDoesHarmAndABlowAtHerCounts()
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        _wild.Counts = _herds.Counts;
        FollowsTheTracks();
        Assert.True(Until(() => _wild.Harmed.Count > 0, 60));
        _wild.BlowsCountBothWays(Cat.Body, Ann, 0.2, 1);
    }

    [Fact]
    public void WhoStandsStillIsHitAndNoFallHurtsThemForAWhile()
    {
        FollowsTheTracks();
        Assert.True(Until(() => _wild.Harmed.Count > 0, 60));
        Assert.Equal((Ann, 0.2, 0.1), Assert.Single(_wild.Harmed));
        Assert.NotEmpty(_wild.Leaps);
        Assert.True(_wild.World.Falls!(Ann, 8));
        Run(Life.FallsFree + 0.1);
        Assert.False(_wild.World.Falls!(Ann, 8));
    }

    /// <summary>Whom she hits lies before her, faces her and gets up again. With no even ground behind them, or something solid, they stay on their feet.</summary>
    [Theory]
    [InlineData("", true)]
    [InlineData("a step", false)]
    [InlineData("a hole", false)]
    [InlineData("a wall", false)]
    public void WhomSheHitsGoesDownWhereThereIsRoom(string behind, bool falls)
    {
        FollowsTheTracks();
        Assert.True(Until(() => Is(Prowl.Lands), 60));
        var (place, way) = (She, Her.Toward(She));
        bool Behind(WorldPosition at) => place.To(Flat.Of(at)) * Math.Cos(Handling.Off(place.Toward(Flat.Of(at)), way) * Math.PI / 180) > 0.4;
        if (behind == "a step") _wild.World.GroundAt = above => (Probe.Yes, above with { Y = Behind(above) ? 0.4 : 0 });
        if (behind == "a hole") _wild.World.GroundAt = above => (Probe.Yes, above with { Y = Behind(above) ? -1 : 0 });
        if (behind == "a wall") _wild.World.Sight = (_, to) => Behind(to) ? Probe.No : Probe.Yes;
        Assert.True(Until(() => _wild.Harmed.Count > 0, 1));
        if (!falls)
        {
            Assert.Empty(_wild.OnFoot);
            Assert.Empty(_wild.Aside);
            return;
        }
        var (who, at, yaw) = Assert.Single(_wild.Aside);
        Assert.Equal(Ann, who);
        Assert.InRange(Flat.Of(at).To(place), 0, 0.1);
        Assert.InRange(Math.Abs(Handling.Off(yaw, She.Toward(Her))), 0, 2);
        Assert.EndsWith("player_knocked", Assert.Single(_wild.OnFoot).Pose);
        Assert.True(Until(() => _wild.OnFoot.All(pose => pose.Over), 3));
        Assert.EndsWith("player_gets_up", _wild.OnFoot[^1].Pose);
        Assert.Equal(2, _wild.OnFoot.Count);
        Assert.All(_wild.World.WalkHolds, hold => Assert.True(hold.Disposed));
    }

    /// <summary>In the step of the blow the game has no looks left: they fall as soon as it has, and not long after the blow any more.</summary>
    [Theory]
    [InlineData(3, true), InlineData(12, false)]
    public void WhomSheHitsFallsWhenTheGameCanSayThatThereIsRoom(int later, bool falls)
    {
        FollowsTheTracks();
        Assert.True(Until(() => Is(Prowl.Lands), 60));
        var free = _wild.World.GroundAt;
        _wild.World.GroundAt = _ => (Probe.Later, default);
        Assert.True(Until(() => _wild.Harmed.Count > 0, 1));
        Assert.Empty(_wild.Aside);
        Run(later * Dt);
        _wild.World.GroundAt = free;
        Run(0.5);
        Assert.Equal(falls ? 1 : 0, _wild.Aside.Count);
        Assert.Equal(falls ? 1 : 0, _wild.OnFoot.Count);
    }

    [Theory]
    [InlineData("left"), InlineData("dead"), InlineData("away"), InlineData("another"), InlineData("moved"), InlineData("mounted")]
    public void ADelayedFallIsOnlyForTheSamePlayerStillOnFoot(string change)
    {
        FollowsTheTracks();
        Assert.True(Until(() => Is(Prowl.Lands), 60));
        var free = _wild.World.GroundAt;
        _wild.World.GroundAt = _ => (Probe.Later, default);
        Assert.True(Until(() => _wild.Harmed.Count > 0, 1));
        _wild.World.GroundAt = free;
        var who = _wild.Players[Ann];
        if (change == "left") _wild.Players.Remove(Ann);
        else if (change == "mounted") _wild.Riding.Add(Ann);
        else if (change == "moved") Put(She.Along(0, 12));
        else _wild.Players[Ann] = change switch
        {
            "dead" => who with { Up = false },
            "away" => who with { Away = true },
            _ => who with { Id = who.Id + 1 },
        };
        Run(Dt);
        Assert.Empty(_wild.Aside);
        Assert.Empty(_wild.OnFoot);
        Assert.Empty(_wild.World.WalkHolds);
    }

    [Fact]
    public void ADelayedFallDoesntCountTheStepItBeganInTwice()
    {
        FollowsTheTracks();
        Assert.True(Until(() => Is(Prowl.Lands), 60));
        _wild.Unloaded = _ => true;
        Assert.True(Until(() => _wild.Harmed.Count > 0, 1));
        Assert.Empty(_wild.OnFoot);
        _wild.Unloaded = _ => false;
        Run(Dt);
        var down = Assert.Single(_wild.OnFoot);
        var getsUp = Life.Knocks!.UpAfter + down.StartsIn;
        for (var i = 1; i * Dt < getsUp; i++) Run(Dt);
        Assert.False(down.Over);
        Run(Dt);
        Assert.True(down.Over);
    }

    [Fact]
    public void AFailedLookWhileTheyLieThereReleasesTheirKeysAndTheHerdGoesOn()
    {
        FollowsTheTracks();
        Assert.True(Until(() => _wild.OnFoot.Count > 0, 60));
        _wild.MissesNextLook = true;
        Run(Dt);
        Assert.Equal(0, _wild.Held);
        Assert.Single(_wild.Bodies);
    }

    [Fact]
    public void IfTakingDodgeFailsTheHuntGoesOn()
    {
        FollowsTheTracks();
        Assert.True(Until(() => Is(Prowl.Lands), 60));
        _wild.World.TakingDodge = static () => throw new InvalidOperationException("the player left");
        Run(0.2);
        Assert.Equal(0, _wild.Held);
        Assert.Single(_wild.World.Warnings);
        Assert.Single(Herd.Horses);
        Assert.True(Is(Prowl.Lands));
        Assert.Single(_wild.Harmed);
    }

    [Fact]
    public void AnotherMountTakesThemOutOfTheFall()
    {
        FollowsTheTracks();
        Assert.True(Until(() => _wild.OnFoot.Count > 0, 60));
        _herds.OthersCarry = player => player == Ann;
        Run(Dt);
        Assert.True(Assert.Single(_wild.OnFoot).Over);
        Assert.Equal(0, _wild.Held);
    }

    [Fact]
    public void AnotherCharacterInTheirPlaceDoesNotInheritTheFall()
    {
        FollowsTheTracks();
        Assert.True(Until(() => _wild.OnFoot.Count > 0, 60));
        var who = _wild.Players[Ann];
        _wild.Players[Ann] = who with { Id = who.Id + 1 };
        _wild.World.Characters[Ann] = new CharacterKey(6, Guid.NewGuid());
        Run(Dt);
        Assert.Equal(0, _wild.Held);
        Assert.False(_wild.World.Falls!(Ann, 8));
    }

    /// <summary>The world ends while somebody lies there: they have their body and their keys back.</summary>
    [Fact]
    public void NobodyStaysOnTheirBackWithoutTheMod()
    {
        FollowsTheTracks();
        Assert.True(Until(() => _wild.OnFoot.Count > 0, 60));
        _herds.Reset();
        Assert.Equal(0, _wild.Held);
    }

    /// <summary>Three leaps stepped aside from, and she sits; meat until she trusts them, then they may get on.</summary>
    [Fact]
    public void SheHuntsSitsDownAndTakesMeatUntilSheTrustsThem()
    {
        SitsDown();
        Assert.Empty(_wild.Harmed);
        var sits = Life.Sitting.Id;
        Assert.Equal(sits, _wild.Shows[Cat.Body].Shows);
        Assert.InRange(Her.To(She), Life.Sits - 1.5, Life.Sits + 1.5);

        var meals = 0;
        var gotUp = false;
        for (var round = 0; round < 40 && !Cat.Bond.Full; round++)
        {
            WalksUp(Cat.Life.ComesTo);
            if (!Until(() => _wild.Prompts.TryGetValue(Cat.Body, out var shown) && shown.Key.Contains("feed"), 5))
            {
                Run(10);
                continue;
            }
            _wild.Prompts[Cat.Body].Accept(Ann);
            meals++;
            Assert.True(Until(() => Cat.Meal is null, 20, () => gotUp |= meals > 1 && _wild.Shows.TryGetValue(Cat.Body, out var step) && step.Shows == Life.SitsUp.Id));
            // Each time they are seen to hold it out to her. She eats sitting, and sits on.
            Assert.Equal((meals, true), (_wild.Hands.Count, _wild.Hands[^1].Disposed));
            if (!Cat.Bond.Full) Assert.Equal(sits, _wild.Shows[Cat.Body].Shows);
        }
        Assert.True(Cat.Bond.Full, $"trust {Cat.Bond.Trust:0.00} after {meals} meals");
        Assert.InRange(meals, 2, 10);
        // For the first one she may have to turn to the hand, and then she sits as it is held out to her.
        Assert.False(gotUp, "the hand was in her reach");
        // Nobody gets on a cat that sits: she gets up for them first.
        var got = new List<uint>();
        Assert.True(Until(() => _wild.Prompts.TryGetValue(Cat.Body, out var shown) && shown.Key.Contains("get-on"), 6, () =>
        {
            if (_wild.Shows[Cat.Body].Shows is var now && (got.Count == 0 || got[^1] != now)) got.Add(now);
        }), "nobody may get on");
        Assert.Contains(Life.SitsUp.Id, got);
        Assert.False(Cat.Mind.Sits);
        Assert.NotEqual(sits, _wild.Shows[Cat.Body].Shows);
    }

    /// <summary>While she sits she looks for a way over the cliffs near by, and runs it with whoever gets on.</summary>
    [Fact]
    public void WhileSheSitsSheFindsHerWayOverTheCliffs()
    {
        SitsDown();
        var edge = Her.Z + 14;
        _wild.Land = at => (Probe.Yes, new(at.X, at.Z > edge ? 5 : 0, at.Z), true);
        // The ground was another one until now.
        Cat.Cliffs = null;
        Assert.True(Until(() => Cat.Cliffs is { Over: true }, 60), "she never stops looking");
        Assert.NotNull(Cat.Cliffs!.Found);
        // And says once in the log what that took.
        Assert.Contains("takes one of", Assert.Single(_wild.World.Notes, note => note.Contains("looked for a round over cliffs")));
        // They come and feed her: it stays the same one, also once she stands up for them.
        var found = Cat.Cliffs.Found;
        for (var round = 0; round < 40 && !Cat.Bond.Full; round++)
        {
            WalksUp(Cat.Life.ComesTo);
            if (!Until(() => _wild.Prompts.TryGetValue(Cat.Body, out var shown) && shown.Key.Contains("feed"), 5))
            {
                Run(10);
                continue;
            }
            _wild.Prompts[Cat.Body].Accept(Ann);
            Assert.True(Until(() => Cat.Meal is null, 20));
        }
        Assert.True(Until(() => _wild.Prompts.TryGetValue(Cat.Body, out var shown) && shown.Key.Contains("get-on"), 6), "nobody may get on");
        Assert.Same(found, Cat.Cliffs?.Found);
        (_wild.World.SeatBody, _wild.World.CanDrive) = (Cat.Body, true);
        _wild.Prompts[Cat.Body].Accept(Ann);
        Assert.NotNull(Cat.Ride);
        Assert.True(Until(() => ((RunRide)Cat.Ride!.Run!).ToCliff is not null, 10), "she goes her ordinary round");
    }

    /// <summary>A hand out of her reach: she gets up, steps there, sits down and eats sitting. Then she purrs.</summary>
    [Fact]
    public void SheGetsUpForAHandOutOfHerReachAndPurrsAfterwards()
    {
        SitsDown();
        WalksUp(Cat.Life.ComesTo + 0.6);
        Assert.True(Until(() => _wild.Prompts.ContainsKey(Cat.Body), 5));
        _wild.Prompts[Cat.Body].Accept(Ann);
        List<uint> shows = [];
        Assert.True(Until(() => Cat.Meal is null, 25, () =>
        {
            if (_wild.Shows.TryGetValue(Cat.Body, out var step) && (shows.Count == 0 || shows[^1] != step.Shows)) shows.Add(step.Shows);
        }));
        var acts = Cat.Life.Acts;
        var order = (uint[])[Life.SitsUp.Id, Life.SitsDown.Id, acts.EatHand!.Id];
        Assert.Equal(order, shows.Where(order.Contains));
        Assert.InRange(Her.To(She), Cat.Life.ComesTo - 0.15, Cat.Life.ComesTo + 0.15);
        _wild.Sounds.Clear();
        Run(Life.Purrs.First - 0.5);
        Assert.Empty(_wild.Sounds);
        Run(1);
        Assert.Equal((Cat.Body, "leopard-purrs"), Assert.Single(_wild.Sounds));
        Run(Life.Purrs.Every);
        Assert.Equal(2, _wild.Sounds.Count(s => s.Cue == "leopard-purrs"));
    }

    /// <summary>The first blow where she sits sends her after them again, the second away until the next day.</summary>
    [Fact]
    public void ABlowSetsHerHuntingAgainAndTheSecondSendsHerAwayUntilTomorrow()
    {
        SitsDown();
        var body = Cat.Body;
        Assert.True(_herds.MayBeHit(body, Ann));
        Assert.True(Until(() => Cat.Plays && Mind.Does == Prowl.Hisses, 1));
        Assert.Equal(0, Mind.Misses);
        Assert.True(Until(() => Mind.Does != Prowl.Hisses, 5));
        Assert.True(_herds.MayBeHit(body, Ann));
        // Ann turns away, and nobody sees her go.
        _looks = Her.Toward(She);
        Put(She);
        Assert.True(Until(() => _wild.Bodies.Count == 0, 40), "she doesn't leave");
        Assert.Single(_wild.Lines, "wild/gone");
        Run(2);
        Assert.Empty(_herds.Herds);
        Assert.Empty(_wild.Prints);

        _wild.Notes.Morning();
        Put(Line[0].At);
        Run(3);
        Assert.Single(_herds.Herds);
        Assert.NotEmpty(_wild.Prints);
    }

    /// <summary>Two blows during one leap both count once she has landed, and send her away until tomorrow.</summary>
    [Fact]
    public void TwoBlowsDuringOneLeapSendHerAwayUntilTomorrow()
    {
        FollowsTheTracks();
        Assert.True(Until(() => Is(Prowl.Leaps), 60));
        _herds.MayBeHit(Cat.Body, Ann);
        Assert.True(Until(() => Is(Prowl.Lands), 5));
        _herds.MayBeHit(Cat.Body, Ann);
        Assert.True(Until(() => !Is(Prowl.Leaps) && !Is(Prowl.Lands), 5));
        Run(Dt);
        Assert.Equal((Life.Blows, true), (Mind.Blows, Mind.GoneToday));
        Assert.True(Mind.Does is Prowl.Startles or Prowl.Flees, $"expected Startles or Flees, got {Mind.Does}");
        Assert.Single(_wild.Lines, "wild/gone");
        _looks = Her.Toward(She);
        Put(She);
        Assert.True(Until(() => _wild.Bodies.Count == 0, 40), "she doesn't leave");
        Run(2);
        Assert.Empty(_herds.Herds);
        Assert.Empty(_wild.Prints);
    }

    /// <summary>What goes wrong with her in the middle of the hunt takes her away, once, and her tracks with her.</summary>
    [Fact]
    public void AnErrorWhileSheHuntsTakesHerAwayAndNothingElse()
    {
        FollowsTheTracks();
        Assert.True(Cat.Plays);
        var broken = Cat.Body;
        _wild.Trips = body => { if (body == broken) throw new IndexOutOfRangeException("made up"); };
        Run(5);
        Assert.Contains("made up", Assert.Single(_wild.World.Warnings), StringComparison.Ordinal);
        Assert.DoesNotContain(broken, _wild.Bodies);
        Assert.Empty(_wild.Prints);
    }

    /// <summary>The dice would lay her tracks over a wall. They lie another way, she hunts whoever comes to their end, and the log says why.</summary>
    [Fact]
    public void HerTracksGoAroundAWallAndTheHuntBeginsAtTheirEnd()
    {
        var (end, home) = (Line[^1].At, _home);
        var toward = home.Toward(end);
        double Y(Flat at) => home.To(at) * Math.Cos(Handling.Off(home.Toward(at), toward) * Math.PI / 180) > 18 ? 15 : 0;
        _wild.World.GroundAt = above => Y(Flat.Of(above)) is var y && y < above.Y ? (Probe.Yes, above with { Y = y }) : (Probe.No, default);
        _wild.Land = at => (Probe.Yes, new(at.X, Y(at), at.Z), true);
        Put(home.Along(toward + 180, 90));
        Assert.True(Until(() => _herds.Herds.Count == 1 && Herd.Hunt!.Told, 10));
        var line = Herd.Hunt!.Line;
        Assert.All(line, print => Assert.Equal(0, Y(print.At)));
        Assert.Contains("0 walls or drops along it", _wild.Infos[^1], StringComparison.Ordinal);
        Put(line[^1].At);
        Assert.True(Until(() => _wild.Bodies.Count == 1, 10), "nobody came");
    }

    /// <summary>An error while the way of her tracks is looked for: there are none, and she hunts whoever comes to where the dice would have ended them.</summary>
    [Fact]
    public void AnErrorBeforeThereAreTracksKeepsNobodyFromTheHunt()
    {
        var broken = true;
        _wild.World.GroundAt = above => broken ? throw new IndexOutOfRangeException("made up") : (Probe.Yes, above with { Y = 0 });
        Put(_home.Along(0, 130));
        Assert.True(Until(() => _wild.World.Warnings.Count > 0, 5));
        broken = false;
        FollowsTheTracks();
        Assert.Contains("made up", Assert.Single(_wild.World.Warnings), StringComparison.Ordinal);
    }

    /// <summary>And what goes wrong with the tracks takes the tracks: she comes all the same.</summary>
    [Fact]
    public void AnErrorInHerTracksTakesOnlyThoseAway()
    {
        _wild.PrintTrips = () => throw new IndexOutOfRangeException("made up");
        FollowsTheTracks();
        Run(5);
        Assert.Contains("made up", Assert.Single(_wild.World.Warnings), StringComparison.Ordinal);
        Assert.Empty(_wild.Prints);
        Assert.Single(_wild.Bodies);
    }

    /// <summary>Who takes to the air ends the hunt: she is her tracks again, and hunts anew who comes on foot.</summary>
    [Fact]
    public void WhoFliesOffIsLeftAlone()
    {
        FollowsTheTracks();
        Put(She, away: true);
        _looks = Her.Toward(She);
        Put(She, away: true);
        Assert.True(Until(() => _wild.Bodies.Count == 0, 35));
        Run(2);
        Assert.Single(_herds.Herds);
        Assert.False(Cat.Plays);
        FollowsTheTracks();
        Assert.Single(_wild.Bodies);
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public void WhereShePCantLeapThereIsNoWildLeopard(bool known)
    {
        if (known) _wild.CanLeap = false;
        else _wild.Refuses = true;
        Put(Line[^1].At);
        Run(60);
        Assert.Empty(_wild.Bodies);
        Assert.Single(_wild.World.Warnings);
        Put(_home.Along(0, 400));
        Run(2);
        Put(Line[^1].At);
        Run(5);
        Assert.Empty(_wild.Bodies);
        Assert.Empty(_wild.Prints);
        Assert.Single(_wild.World.Warnings);
    }

    /// <summary>One that couldn't leap where she was took all the others in the world with her until the server started again. She goes for the day, and only with a second one on the same day it isn't the place.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void OneThatCantLeapWhereSheIsDoesntTakeTheOthersWithHer(bool twice)
    {
        _wild.Refuses = true;
        FollowsTheTracks();
        Assert.True(Until(() => _wild.Bodies.Count == 0, 60), "she stands there for good");
        Assert.True(_wild.Notes.IsAway(_plan.Square));
        if (twice)
        {
            // An admin's leopard has its tracks by chance: no herd of horses is to live where they end.
            foreach (var square in HerdSquare.Near(new(5000, 5000), 1000))
                foreach (var mount in Mounts.All)
                    if (mount.Wild is { } life) _wild.Notes.Nothing(square with { Map = life.Map }, 1);
            Put(new(5000, 5000));
            Run(1);
            var answer = _herds.Visit(Ann, 90, Mounts.Find(WildCat.Key));
            Assert.True(Until(() => answer.IsCompleted, WildNumbers.VisitWaits + 2));
            Run(1);
            Put(Assert.Single(_herds.Freed).Hunt!.Line[^1].At);
            Assert.True(Until(() => _wild.Bodies.Count == 1, 10), "nobody came");
            Assert.True(Until(() => _wild.Bodies.Count == 0, 60), "she stands there for good");
        }
        Assert.Equal(twice ? 2 : 1, _wild.World.Warnings.Count);
        _wild.Refuses = false;
        Put(_home.Along(0, 400));
        Run(2);
        _wild.Notes.Record.Day++;
        Put(Line[^1].At);
        Assert.Equal(!twice, Until(() => _wild.Bodies.Count == 1, 10));
    }
}
