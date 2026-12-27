// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Which clip a tamed dragon shows for what its rider does.</summary>
public sealed class OwnLooksTests
{
    private const double Step = 1 / 30.0;

    private sealed class Show
    {
        internal readonly OwnWay Way = new(new(0, 0, 26), Quaternion.Identity);
        internal readonly OwnLooks Looks = new();
        /// <summary>The states of the graph, and when each began.</summary>
        internal readonly List<(string State, double At)> States = [];
        internal readonly List<string> Played = ["glide"];
        internal readonly List<(double At, bool Burns)> Fire = [];
        internal double Clock;

        /// <summary>Seconds for which it has been held back.</summary>
        private double _held;

        internal Show Fly(double seconds, AirWish wish, bool fires = false, bool held = false)
        {
            if (!held) _held = 0;
            var first = true;
            for (var end = Clock + seconds; Clock < end - 1e-9; Clock += Step)
            {
                (Way.Opens, Way.Late, Way.Still) = (Looks.Opens, Looks.Late, Looks.Rests);
                _ = Way.Step(Step, first ? wish : wish with { Beats = false, Rolls = 0 }, true, null, out _);
                first = false;
                if (Looks.Step(Step, Way, held ? _held : null, fires))
                {
                    Played.Add(Looks.Clip.Name);
                    States.Add((Looks.Clip.Shown, Clock));
                }
                if (held) _held += Step;
                if (Fire.Count == 0 || Fire[^1].Burns != Looks.Burns) Fire.Add((Clock, Looks.Burns));
            }
            return this;
        }

        /// <summary>One step in which something is in her way.</summary>
        internal Show Hit(AirMet met, AirWish wish)
        {
            (Way.Opens, Way.Late, Way.Still) = (Looks.Opens, Looks.Late, Looks.Rests);
            _ = Way.Step(Step, wish, true, null, out _, met);
            if (Looks.Step(Step, Way, null, false))
            {
                Played.Add(Looks.Clip.Name);
                States.Add((Looks.Clip.Shown, Clock));
            }
            Clock += Step;
            return this;
        }

        internal string Told => string.Join(" ", Played);
    }

    private static AirWish Keys(double forward = 0, bool sprint = false, bool beats = false, int rolls = 0, double pitch = Wings.LevelLook) => OwnWayTests.Keys(forward, 0, sprint, beats, false, rolls, 0, pitch);

    [Fact]
    public void EveryClipIsInHerGraph()
    {
        var graph = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "dragon.animations.json"))).RootElement.GetProperty("animations").GetProperty("dragon-moves").GetProperty("states");
        foreach (var clip in OwnClips.All.Concat([DragonClips.Dive, DragonClips.DiveFireIn, DragonClips.DiveFire, DragonClips.DiveFireOut, DragonClips.PullOut, DragonClips.PullOutFire, .. DragonRideClips.Made.All.SelectMany(f => new[] { f.Clip, f.Hard })]))
            Assert.True(graph.TryGetProperty(clip.Shown, out _), clip.Shown);
        Assert.All(OwnClipSet.Made.Soars.Concat(OwnGround.All.Select(c => c.Shown)), shown => Assert.True(graph.TryGetProperty(shown, out _), shown));
        Assert.All(OwnClips.All.Where(c => !c.Loops), c => Assert.True(DragonClips.After(c).Loops, c.Name));
    }

    // -------------------------------------------------------------------------------- strokes and rests

    /// <summary>Forward held on the level: she strokes until she has her speed, and then rests between a few strokes; nobody sees that in her speed.</summary>
    [Fact]
    public void OnceSheHasHerSpeedSheStrokesTwiceAndRestsInTurn()
    {
        var show = new Show().Fly(0.5, Keys(1));
        Assert.Equal(OwnLook.Beat, show.Looks.Look);
        for (var i = 0; i < 200 && show.Way.Speed < OwnNumbers.Works - OwnNumbers.StrivesFrom; i++)
        {
            Assert.Equal(OwnLook.Beat, show.Looks.Look);
            show.Fly(Step, Keys(1));
        }
        show.Fly(8, Keys(1));
        var (first, strokes, fastest, slowest) = (show.States.Count, new List<int> { 0 }, 0.0, 100.0);
        for (var end = show.Clock + 60; show.Clock < end;)
        {
            var before = show.States.Count;
            show.Fly(Step, Keys(1));
            if (show.States.Count > before && show.Looks.Look == OwnLook.Beat) strokes.Add(0);
            if (show.Looks.Pushes) strokes[^1]++;
            (fastest, slowest) = (Math.Max(fastest, show.Way.Speed), Math.Min(slowest, show.Way.Speed));
        }
        // The first and the last may have been cut.
        Assert.All(strokes.Skip(1).SkipLast(1), n => Assert.Equal((int)OwnNumbers.StrokesInTurn, n));
        var began = show.States.Skip(first).ToList();
        var held = began.Where(s => s.State is "ride_glide" or "ride_soar_left" or "ride_soar_right").Select(s => s.State).ToList();
        var rests = began.Zip(began.Skip(1)).Where(p => held.Contains(p.First.State)).Select(p => p.Second.At - p.First.At).ToList();
        Assert.InRange(rests.Count, 5, 8);
        Assert.All(rests, r => Assert.InRange(r, OwnNumbers.RestsLeast - 0.05, OwnNumbers.RestsMost + 0.05));
        // They don't tick like a clock.
        Assert.True(rests.Max() - rests.Min() > 0.3, string.Join(" ", rests));
        // Nor does she do the same in each of them: every other time she looks down at the land, now on this side and now on that.
        Assert.All(held.Zip(held.Skip(2)), p => Assert.True(p.First == p.Second ? p.First == "ride_glide" : p.First != "ride_glide" && p.Second != "ride_glide", string.Join(" ", held)));
        Assert.Contains("ride_soar_left", held);
        Assert.Contains("ride_soar_right", held);
        Assert.InRange(slowest, OwnNumbers.Works - 1.2, OwnNumbers.Works);
        Assert.InRange(fastest, OwnNumbers.Works - 0.3, OwnNumbers.Works + 0.3);
    }

    /// <summary>Up a gentle way every stroke counts, and with the boost.</summary>
    [Theory]
    [InlineData(8, false, false), InlineData(20, false, true), InlineData(0, true, true)]
    public void SheDoesNotRestWhileItGainsHerSomething(double up, bool sprint, bool hard)
    {
        var show = new Show().Fly(12, Keys(1, sprint, pitch: OwnNumbers.Air.LookFor(up)));
        for (var i = 0; i < 600; i++) Assert.Equal(sprint ? OwnLook.Race : hard ? OwnLook.Drive : OwnLook.Beat, show.Fly(Step, Keys(1, sprint, pitch: OwnNumbers.Air.LookFor(up))).Looks.Look);
    }

    /// <summary>A big wing doesn't stroke on its side: held out through all of a turn, and the strokes come after it.</summary>
    [Theory]
    [InlineData(1), InlineData(-1)]
    public void InASteepTurnHerWingsAreStill(int side)
    {
        // Into the middle of a stroke.
        var show = new Show().Fly(8, Keys(1));
        while (show.Looks.Look != OwnLook.Beat) show.Fly(Step, Keys(1));
        show.Fly(1.2, Keys(1)).Fly(2, OwnWayTests.Keys(1, side, false, false, false, 0, 0, Wings.LevelLook));
        for (var i = 0; i < 300; i++)
        {
            show.Fly(Step, OwnWayTests.Keys(1, side, false, false, false, 0, 0, Wings.LevelLook));
            Assert.NotEqual(OwnLook.Beat, show.Looks.Look);
            Assert.False(show.Looks.Pushes);
        }
        var (turned, on) = (show.Clock, Keys(1) with { Yaw = null });
        while (show.Looks.Look != OwnLook.Beat && show.Clock < turned + 10) show.Fly(Step, on);
        Assert.InRange(show.Clock - turned, OwnNumbers.BanksFor, 2);
    }

    /// <summary>Her nose goes down with the look, and her wings with her nose: from wherever they are in a stroke, or held out.</summary>
    [Fact]
    public void IntoADiveHerWingsGoWithTheLook()
    {
        for (var into = 0.0; into < 9; into += 0.17)
        {
            var show = new Show().Fly(9 + into, Keys(1));
            var asked = show.Clock;
            // As a hand does it: down to there in a third of a second.
            while (show.Looks.Look != OwnLook.Tuck && show.Clock < asked + 1)
            {
                var goes = Math.Min(1, (show.Clock - asked) / 0.35);
                show.Fly(Step, Keys(1, pitch: double.Lerp(Wings.LevelLook, -55, goes * goes * (3 - 2 * goes))));
            }
            Assert.InRange(show.Clock - asked, 0.1, 0.34);
        }
    }

    /// <summary>A short dip is one: her wings give a little and are out again, and she never gets to the clip of a long dive.</summary>
    [Theory]
    [InlineData(0.1), InlineData(0.25), InlineData(0.6)]
    public void AShortDipIsNoLongDive(double seconds)
    {
        var show = new Show().Fly(9, Keys(1)).Fly(seconds, Keys(1, pitch: -55)).Fly(1.6, Keys(1));
        Assert.DoesNotContain(OwnClipSet.NameOf(OwnLook.Dive), show.Played);
        Assert.Contains(show.Looks.Look, new OwnLook?[] { OwnLook.Glide, OwnLook.Beat, OwnLook.Unfold });
    }

    // -------------------------------------------------------------------------------- her fire

    private const double Drawn = OwnNumbers.DrawsFor;

    /// <summary>Her wings go on as they were, whatever her head does: into her fire and out of it as far through the beat as she was.</summary>
    [Theory]
    [InlineData(1, false, "beat", "beat")]
    [InlineData(0, false, "glide", "glide")]
    [InlineData(1, true, "race", "drive")]
    [InlineData(-1, true, "hover", "hover")]
    public void SheBurnsInTheLoopSheIsInAndHerWingsGoOn(int forward, bool sprint, string loop, string burns)
    {
        for (var more = 0.0; more < 3; more += 0.37)
        {
            // Up a gentle way she beats without a rest.
            var keys = Keys(forward, sprint, pitch: loop == "beat" ? OwnNumbers.Air.LookFor(8) : Wings.LevelLook);
            var show = new Show().Fly(8 + more, keys);
            Assert.Equal("ride_" + loop, show.Looks.Clip.Name);
            var (began, seconds) = (show.Clock, show.Looks.Clip.Seconds);
            var at = show.Looks.At;
            show.Fly(Step, keys, true);
            Assert.Equal((("burn_" + burns, "burn_" + burns + "_on"), true, false), ((show.Looks.Clip.Name, show.Looks.Clip.Shown), show.Looks.Lights, show.Looks.Burns));
            // As far through the loop, however long each of the two is.
            Assert.Equal((at + Step) / seconds % 1, show.Looks.At / show.Looks.Clip.Seconds % 1, 0.001);
            show.Fly(3, keys, true);
            Assert.True(show.Looks.Burns);
            (at, seconds) = (show.Looks.At, show.Looks.Clip.Seconds);
            show.Fly(Step, keys);
            Assert.Equal((("ride_" + loop, "ride_" + loop + "_on"), false), ((show.Looks.Clip.Name, show.Looks.Clip.Shown), show.Looks.Burns));
            Assert.Equal((at + Step) / seconds % 1, show.Looks.At / show.Looks.Clip.Seconds % 1, 0.001);
            // Nothing else was played, and the first flame came as long after the key as the clip needs for it, the last one with the key.
            Assert.Equal(["burn_" + burns + "_on", "ride_" + loop + "_on"], show.States.Where(s => s.At > began - Step / 2).Select(s => s.State));
            Assert.InRange(show.Fire[1].At - began, Drawn - Step, Drawn + Step);
            Assert.InRange(show.Fire[2].At - began, 3, 3 + 2 * Step);
        }
    }

    [Fact]
    public void ATapIsAShortBreathAndAShorterOneNone()
    {
        var tap = new Show().Fly(Drawn + 0.1, Keys(), true).Fly(5, Keys());
        Assert.Equal("glide burn_glide ride_glide", tap.Told);
        Assert.InRange(tap.Fire[2].At - tap.Fire[1].At, OwnNumbers.BurnsLeast - Step, OwnNumbers.BurnsLeast + 2 * Step);
        var none = new Show().Fly(Drawn / 2, Keys(), true).Fly(3, Keys());
        Assert.Equal("glide burn_glide ride_glide", none.Told);
        Assert.Single(none.Fire);
    }

    /// <summary>While it burns she does what the keys say, stroke for stroke, and the jet never breaks off for it.</summary>
    [Fact]
    public void SheStrokesAndStandsAndDivesWhileItBurns()
    {
        var show = new Show().Fly(2, Keys(), true).Fly(0.2, Keys(beats: true), true);
        Assert.Equal(("burn_beat", 2.0), (show.Looks.Clip.Name, Math.Round(show.States[^1].At, 1)));
        // One stroke for one press.
        show.Fly(4, Keys(), true);
        Assert.Equal("glide burn_glide burn_beat burn_glide", show.Told);
        show.Fly(0.1, Keys(1, sprint: true), true);
        Assert.Equal("burn_drive", show.Looks.Clip.Name);
        show.Fly(6, Keys(-1, sprint: true), true);
        Assert.Equal("burn_hover", show.Looks.Clip.Name);
        show.Fly(6, Keys(1, sprint: true), true).Fly(5, Keys(pitch: -65), true);
        Assert.Equal("burn_dive", show.Looks.Clip.Name);
        show.Fly(3, Keys(), true);
        Assert.Equal("burn_glide", show.Looks.Clip.Name);
        Assert.Equal([false, true], show.Fire.Select(f => f.Burns));
        Assert.All(show.Played.Skip(1), c => Assert.StartsWith("burn_", c, StringComparison.Ordinal));
        // Every loop but the very first begins from its beginning.
        Assert.Equal("burn_glide_on", Assert.Single(show.States, s => s.State.EndsWith("_on", StringComparison.Ordinal)).State);
    }

    /// <summary>A key in the moment in which she draws breath waits for the first flame, and isn't lost.</summary>
    [Fact]
    public void WhatIsPressedWhileSheDrawsBreathComesWithTheFirstFlame()
    {
        var show = new Show().Fly(2, Keys()).Fly(Step, Keys(), true).Fly(1, Keys(beats: true), true);
        Assert.Equal("glide ride_glide burn_glide burn_beat", show.Told);
        Assert.InRange(show.States[^1].At - 2, Drawn - Step, Drawn + 2 * Step);
    }

    [Fact]
    public void ADiveWithFireInIt()
    {
        // Out of the dive she is in, as deep as it is: her wings are shut in the one and half shut in the other.
        foreach (var (seconds, pitch, from) in new[] { (2.2, -45, "ride_dive"), (6.0, -65, "ride_plunge") })
        {
            var show = new Show().Fly(seconds, Keys(pitch: pitch));
            Assert.Equal(from, show.Looks.Clip.Name);
            show.Fly(2, Keys(pitch: pitch), true);
            Assert.Equal(("burn_dive", true), (show.Looks.Clip.Name, show.Looks.Burns));
            show.Fly(Step, Keys(pitch: pitch));
            Assert.Equal(("ride_dive", "ride_dive_on"), (show.Looks.Clip.Name, show.Looks.Clip.Shown));
            show.Fly(4, Keys());
            Assert.EndsWith(" ride_glide", show.Told, StringComparison.Ordinal);
            Assert.Matches("ride_(unfold|burst) ride_glide$", show.Told);
        }
    }

    [Fact]
    public void ARollBeginsAtOnceAndEndsItsFire()
    {
        var show = new Show().Fly(3, Keys(1), true).Fly(Step, Keys(1, rolls: -1), true);
        Assert.Equal(("ride_roll_left", false, false), (show.Looks.Clip.Name, show.Looks.Burns, show.Looks.Aims));
        show.Fly(OwnClipSet.Made.Roll(-1).Clip.Seconds + 0.2, Keys(1), true);
        Assert.Equal("burn_glide_on", show.Looks.Clip.Shown);
    }

    /// <summary>Her jaws shut before she does anything nobody pressed a key for; what is pressed comes at once.</summary>
    [Fact]
    public void AfterItHerJawsShutUnlessAKeySaysOtherwise()
    {
        // She stood in the air, and would tip forward.
        var show = new Show().Fly(6, Keys(-1, sprint: true)).Fly(2, Keys(-1, sprint: true), true);
        var ends = show.Clock;
        show.Fly(2, Keys(1));
        Assert.Equal(["ride_hover_on", "ride_tip"], show.States.SkipWhile(s => s.At < ends - Step / 2).Take(2).Select(s => s.State.Replace("_low", "", StringComparison.Ordinal).Replace("_high", "", StringComparison.Ordinal)));
        Assert.InRange(show.States.First(s => s.State.StartsWith("ride_tip", StringComparison.Ordinal)).At - ends, OwnNumbers.ShutsJaws - Step, OwnNumbers.ShutsJaws + 2 * Step);
        show = new Show().Fly(2, Keys(), true).Fly(Step, Keys());
        ends = show.Clock;
        show.Fly(Step, Keys(beats: true));
        Assert.StartsWith("ride_flap", show.States[^1].State, StringComparison.Ordinal);
        Assert.InRange(show.States[^1].At - ends, 0, Step);
    }

    // -------------------------------------------------------------------------------- held back

    /// <summary>Her jaws open while it gathers, in the loop she is in; from all of it on she trembles; and let go it burns out of that very pose. Her wings go on through all of it.</summary>
    [Theory]
    [InlineData(1, false, "beat", "beat")]
    [InlineData(0, false, "glide", "glide")]
    [InlineData(1, true, "race", "drive")]
    [InlineData(-1, true, "hover", "hover")]
    public void HeldBackItGathersAndThenItComes(int forward, bool sprint, string loop, string burns)
    {
        var keys = Keys(forward, sprint, pitch: loop == "beat" ? OwnNumbers.Air.LookFor(8) : Wings.LevelLook);
        var show = new Show().Fly(8.3, keys);
        var began = show.Clock;
        double wings = 0, last = show.Looks.At / show.Looks.Clip.Seconds % 1, seconds = show.Looks.Clip.Seconds;
        for (var i = 0; i < 60; i++)
        {
            show.Fly(Step, keys, held: true);
            var now = show.Looks.At / show.Looks.Clip.Seconds % 1;
            wings = Math.Max(wings, (now - last + 1) % 1 * seconds);
            (last, seconds) = (now, show.Looks.Clip.Seconds);
            Assert.Equal((true, true, false, false), (show.Looks.Aims, show.Looks.Holds, show.Looks.Lights, show.Looks.Burns));
            Assert.Equal("burn_" + burns, show.Looks.Clip.Name);
        }
        show.Fly(1, keys, true);
        Assert.Equal((false, true), (show.Looks.Holds, show.Looks.Burns));
        show.Fly(2, keys);
        Assert.Equal([$"hold_{burns}_on", $"hold_{burns}_full", $"burn_{burns}_go", $"ride_{loop}_on"], show.States.Where(s => s.At > began - Step / 2).Take(4).Select(s => s.State));
        Assert.InRange(show.States.Single(s => s.State == $"hold_{burns}_full").At - began, DragonCharge.Full - Step, DragonCharge.Full + Step);
        // Not one step in which her wings stood still or jumped.
        Assert.InRange(wings, Step - 0.001, Step + 0.001);
        // And the first flame comes a moment after they let go.
        Assert.InRange(show.Fire[1].At - began - 2, Drawn - Step, Drawn + Step);
    }

    /// <summary>What nothing came of ends without the last flames being snapped at.</summary>
    [Fact]
    public void BrokenOffHerJawsOnlySink()
    {
        var show = new Show().Fly(2, Keys()).Fly(0.3, Keys(), held: true).Fly(2, Keys());
        Assert.Equal(["hold_glide_on", "ride_glide_off"], show.States.TakeLast(2).Select(s => s.State));
        Assert.Single(show.Fire);
        // A roll takes her head at once, and nothing of it is left after it.
        show = new Show().Fly(2, Keys()).Fly(0.8, Keys(), held: true).Fly(Step, Keys(rolls: 1));
        Assert.Equal(("ride_roll_right", false, false), (show.Looks.Clip.Name, show.Looks.Holds, show.Looks.Aims));
        show.Fly(4, Keys());
        Assert.DoesNotContain(show.States, s => s.State.EndsWith("_off", StringComparison.Ordinal));
    }

    /// <summary>While her jaws still open the end of a beat is no reason for another loop; a key is one. With all of it held she flies on as ever.</summary>
    [Fact]
    public void HoldingItBackSheDoesWhatTheKeysSay()
    {
        var show = new Show().Fly(3, Keys()).Fly(0.6, Keys(), held: true).Fly(0.5, Keys(beats: true), held: true);
        Assert.Equal("hold_beat", show.States[^1].State);
        show = new Show().Fly(3, Keys()).Fly(12, Keys(1), held: true);
        Assert.True(show.States.Count(s => s.State is "hold_beat" or "hold_glide" or "hold_drive") > 1, string.Join(" ", show.States.Select(s => $"{s.State} {s.At:0.0}")));
        Assert.DoesNotContain(show.States, s => s.State.StartsWith("hold_", StringComparison.Ordinal) && !s.State.EndsWith("_on", StringComparison.Ordinal) && s.At is > 3 and < 3 + DragonCharge.Full - Step);
        show = new Show().Fly(3, Keys()).Fly(5, Keys(pitch: -65), held: true);
        Assert.Equal("burn_dive", show.Looks.Clip.Name);
    }

    /// <summary>Every state of a fire that is held back is in the graph, with the beat of the loop it stands for; and what her head does lasts as long as the charge takes.</summary>
    [Fact]
    public void TheGraphHoldsItBackToo()
    {
        var root = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "dragon.animations.json"))).RootElement.GetProperty("animations").GetProperty("dragon-moves");
        var (states, layers) = (root.GetProperty("states"), root.GetProperty("layers").EnumerateArray().ToDictionary(l => l.GetProperty("name").GetString()!, l => l));
        string Breath(string state) => layers["breath"].GetProperty("states").GetProperty(state).GetProperty("clip").GetString()!;
        foreach (var look in OwnClipSet.Burning)
        {
            var burns = OwnClipSet.Made.Fire(look);
            var (loop, on) = (burns.Clip.Shown, burns.On!);
            foreach (var (held, like, breath) in new[] { (OwnClipSet.HeldBack(loop), loop, "burn_breath_full"), (OwnClipSet.HeldBack(on), on, "burn_breath_held"), (OwnClipSet.HeldFull(on), on, "burn_breath_full"), (OwnClipSet.LetGo(on), on, "burn_breath_go") })
            {
                // Out of one that shows the same clip already there is nothing to fade, and a fade would hold her wings still for as long as it lasts ("sync").
                var same = held == OwnClipSet.HeldFull(on) || held == OwnClipSet.LetGo(on);
                foreach (var one in states.GetProperty(like).EnumerateObject())
                    Assert.Equal((held, one.Name, same && one.Name == "blendIn" ? "0" : one.Value.GetRawText()), (held, one.Name, states.GetProperty(held).GetProperty(one.Name).GetRawText()));
                Assert.Equal(breath, Breath(held));
                Assert.Equal(layers["aim"].GetProperty("states").GetProperty(like).GetRawText(), layers["aim"].GetProperty("states").GetProperty(held).GetRawText());
            }
            Assert.Equal(("burn_breath_go", "burn_breath"), (Breath(on), Breath(loop)));
        }
        foreach (var look in OwnClipSet.Burning.Append(OwnLook.Race))
        {
            var (on, off) = (OwnClipSet.Made.Of(look)!.On!, OwnClipSet.BrokenOff(OwnClipSet.Made.Of(look)!.On!));
            Assert.Equal(states.GetProperty(on).GetRawText(), states.GetProperty(off).GetRawText());
            // No jaws clap shut there; and her head comes home as after a fire.
            Assert.False(layers["breath"].GetProperty("states").TryGetProperty(off, out _), off);
            Assert.True(layers["aim"].GetProperty("states").TryGetProperty(off, out _), off);
        }
    }

    /// <summary>The clips of it are cut out of the one breath there is, on the very picture on which the code lets it go.</summary>
    [Fact]
    public void TheRecipeCutsItWhereTheCodeLetsItGo()
    {
        var clips = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "art", "dragon", "game", "cook.steps.json"))).RootElement.EnumerateArray()
            .Where(s => s.TryGetProperty("clips", out _)).SelectMany(s => s.GetProperty("clips").EnumerateObject()).ToDictionary(c => c.Name, c => c.Value);
        var (back, goes) = (clips["dragon.burn_breath_held.once"], clips["dragon.burn_breath_go.once"]);
        double At(JsonElement clip, int i) => clip.GetProperty("trim")[i].GetDouble();
        Assert.Equal(DragonCharge.Full, At(back, 1) / back.GetProperty("speed").GetDouble(), 0.001);
        // One ends where the other begins, and that one lasts until the one that goes round and round follows, at the end of the longest beat.
        Assert.Equal((OwnNumbers.HeldAt, OwnNumbers.HeldAt), (At(back, 1), At(goes, 0)), (x, y) => Math.Abs(x.Item1 - y.Item1) < 0.0001 && Math.Abs(x.Item2 - y.Item2) < 0.0001);
        Assert.True(At(goes, 1) - At(goes, 0) > OwnNumbers.BreathesAnew + 2.5);
        // And longer than the wait for the end of a beat, when somebody burns on.
        Assert.True(At(goes, 1) - At(goes, 0) > OwnNumbers.BreathesAnew + OwnClipSet.Burning.Max(look => OwnClipSet.Made.Fire(look).Clip.Seam));
    }

    // -------------------------------------------------------------------------------- the clips for a rider's hand

    private static Show Quick() => new();

    [Fact]
    public void TheyAreAllThereAndInHerGraph()
    {
        var graph = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "dragon.animations.json"))).RootElement.GetProperty("animations").GetProperty("dragon-moves").GetProperty("states");
        foreach (var show in OwnClipSet.Made.All)
            foreach (var state in new[] { show.Clip.Shown, show.Low?.Clip.Shown, show.Out, show.Again, show.Clip is { Loops: true, Fast: 1 } ? show.On : null })     // on her feet it is only the stem of the others
                Assert.True(state is null || graph.TryGetProperty(state, out _), state);
        Assert.DoesNotContain(Enum.GetValues<OwnLook>(), look => OwnClipSet.Made.Of(look) is null);
        // Each loop and the one she burns in are one beat, and one goes on where the other was.
        Assert.All(OwnClipSet.Burning, look =>
        {
            var (flies, burns) = (OwnClipSet.Made.Of(look)!, OwnClipSet.Made.Fire(look));
            Assert.Equal((flies.Clip.Seconds, flies.Clip.Seam, true, true), (burns.Clip.Seconds, burns.Clip.Seam, flies.On is not null, burns.On is not null));
            Assert.Equal(flies.Bottom, burns.Bottom);
            foreach (var on in new[] { flies.On!, burns.On! }) Assert.True(graph.GetProperty(on).GetProperty("sync").GetBoolean(), on);
        });
        Assert.InRange(OwnClipSet.Made.LowLate, 0.2, 0.4);
    }

    /// <summary>Rising ground, a wall aslant and a wall head-on: the blow is seen in the same step, once, and for long enough, and then she flies or stands as her rider wants.</summary>
    [Theory]
    [InlineData(0, 0.9f, -0.43f, 20, "ride_beat")]
    [InlineData(-0.8f, 0, -0.6f, 20, "ride_beat")]
    [InlineData(0, 0, -1, 34, null)]
    public void ABlowIsSeenAtOnceAndToItsEnd(float x, float y, float z, float hits, string? then)
    {
        var show = Quick().Fly(4, Keys(1));
        Assert.Equal("glide ride_beat", show.Told);
        show.Hit(new AirMet(new(x, y, z), hits), Keys(1));
        Assert.Equal(OwnClipSet.Made.Of(OwnLook.Bump)!.Clip.Name, show.Looks.Clip.Name);
        var at = show.Clock;
        show.Fly(6, Keys(1));
        Assert.Equal("ride_bump", show.Played[2]);
        Assert.DoesNotContain("ride_bump", show.Played.Skip(3));
        Assert.InRange(show.States[2].At - at, 0.8, 1.6);
        if (then is not null) Assert.Equal(then, show.Played[3].Replace("_low", "", StringComparison.Ordinal));
        Assert.True(show.Looks.Clip.Loops, show.Told);
    }

    /// <summary>She touches the ground out of a steep way and goes down by herself from there: the clip plays on, and the graph's two numbers go over to a wild one's without a jerk.</summary>
    [Fact]
    public void HerNeckDoesNotJerkWhenSheGoesDownByHerself()
    {
        var show = Quick().Fly(8, Keys(1, pitch: -40)).Hit(new(new(0, 0.9f, -0.43f), 20), Keys(1));
        var was = show.Looks.Numbers(Step, show.Way.Step(Step, Keys(1), true, null, out _), show.Way, 0.8);
        Assert.True(was.Climb < -0.4, $"{was}");
        for (var i = 0; i < 12; i++)
        {
            var now = show.Looks.Leaves(Step, -0.2, 0.3);
            Assert.True(Math.Abs(now.Turn - was.Turn) < 0.15 && Math.Abs(now.Climb - was.Climb) < 0.15, $"{i}: {was} {now}");
            was = now;
        }
        Assert.Equal((-0.2, 0.3), was);
    }

    [Fact]
    public void ASecondBlowBeginsItAnew()
    {
        var show = Quick().Fly(8, Keys(1)).Hit(new(new(0, 0.9f, -0.43f), 20), Keys(1)).Fly(0.5, Keys(1)).Hit(new(new(0, 0.5f, -0.87f), 20), Keys(1));
        Assert.Equal(["ride_bump", OwnClipSet.Made.Of(OwnLook.Bump)!.Again], [show.States[^2].State.Replace("_high", "", StringComparison.Ordinal), show.States[^1].State]);
        Assert.InRange(show.Looks.At, 0, Step);
        Assert.Equal("ride_beat", show.Fly(6, Keys(1)).Looks.Clip.Name);
    }

    [Fact]
    public void EveryKeyIsSeenAtOnceAndGoesOverByItself()
    {
        Assert.Equal("glide ride_beat ride_glide", Quick().Fly(8, Keys(1)).Fly(8, Keys()).Told);
        Assert.Equal("glide ride_surge ride_race", Quick().Fly(8, Keys(1, sprint: true)).Told);
        Assert.Equal("glide ride_flap ride_glide", Quick().Fly(8, Keys(beats: true)).Told);
        // Whichever way her wings are then: at the bottom of a beat it is the slower twin.
        Assert.Equal("glide ride_brake ride_hover ride_tip ride_beat", Quick().Fly(6, Keys(-1, sprint: true)).Fly(6, Keys(1)).Told.Replace("_low", "", StringComparison.Ordinal));
        Assert.Equal("glide ride_roll_left ride_beat", Quick().Fly(4, Keys(1, rolls: -1)).Told);
        // Half shut, shut, and open again in one go.
        var dive = Quick().Fly(6, Keys(pitch: -65));
        Assert.Equal("glide ride_glide ride_tuck ride_dive ride_fold ride_plunge", dive.Told);
        Assert.EndsWith("ride_plunge ride_burst ride_glide", dive.Fly(3, Keys()).Told, StringComparison.Ordinal);
        Assert.Equal("glide ride_glide ride_tuck ride_dive ride_unfold ride_glide", Quick().Fly(2.2, Keys(pitch: -45)).Fly(3, Keys()).Told);
        foreach (var keys in new[] { Keys(1), Keys(1, sprint: true), Keys(beats: true), Keys(-1, sprint: true), Keys(1, rolls: 1) })
            Assert.True(Quick().Fly(1, Keys()).Fly(Step, keys).States[^1].At > 0.99);
    }

    [Fact]
    public void HeldSpaceBeatsInOneFlowAndNeverStandsStill()
    {
        var show = Quick();
        for (var i = 0; i < 300; i++) show.Fly(Step, OwnWayTests.Keys(beating: true));
        Assert.StartsWith("ride_flap ride_flap_again ride_flap", string.Join(' ', show.States.Select(s => s.State)), StringComparison.Ordinal);
        Assert.All(show.States.Zip(show.States.Skip(1)), s => Assert.InRange(s.Second.At - s.First.At, OwnClipSet.Made.BeatWait - 0.05, OwnClipSet.Made.BeatWait + 0.05));
    }

    /// <summary>Whatever her wings do when a key is pressed: at the bottom of a beat they come up first, and height and speed come with the stroke one sees.</summary>
    [Fact]
    public void AStrokeAskedForAtTheBottomOfABeatComesAsItsSlowerTwin()
    {
        var beat = OwnClipSet.Made.Of(OwnLook.Beat)!;
        var seen = new HashSet<string>();
        for (var at = 0.1; at < beat.Clip.Seconds; at += 0.13)
        {
            var show = Quick().Fly(at, Keys(1));
            // As they are in the step in which it begins.
            var bottom = beat.IsLow(show.Looks.At + Step);
            show.Fly(Step, Keys(1, beats: true));
            var state = show.States[^1].State;
            seen.Add(state);
            Assert.True(bottom == (state == "ride_flap_low"), $"{at:0.00}: {state}");
            // When the wings of that clip press, she rises.
            var presses = (state == "ride_flap_low" ? OwnClipSet.Made.Of(OwnLook.Flap)!.Low! : OwnClipSet.Made.Of(OwnLook.Flap)!).Presses!.Value;
            show.Fly(presses.From - 0.1, Keys(1));
            Assert.True(show.Way.Lift < 0.5, $"{at:0.00}: {show.Way.Lift}");
            show.Fly(presses.To - presses.From, Keys(1));
            Assert.True(show.Way.Lift > 6, $"{at:0.00}: {show.Way.Lift}");
        }
        Assert.Equal(["ride_flap_high", "ride_flap_low"], seen.Order());
    }

    [Theory]
    [InlineData(20, 0, false)]
    [InlineData(35, 0, false)]
    [InlineData(90, 0, true)]
    [InlineData(-90, 0, true)]
    [InlineData(0, 1, true)]
    public void SheThrowsHerselfOnlyIntoATurnThatIsWorthIt(double yaw, double side, bool hard)
    {
        var show = new Show();
        show.Fly(1, OwnWayTests.Keys(1)).Fly(2, OwnWayTests.Keys(1, side, yaw: yaw));
        Assert.Equal(hard, show.Played.Contains(yaw < 0 ? "ride_whip_left" : "ride_whip_right"));
        Assert.Equal(hard ? 1 : 0, show.Played.Count(c => c.StartsWith("ride_whip", StringComparison.Ordinal)));
    }

    [Fact]
    public void HerPoseLeansIntoATurnBeforeHerBodyDoes()
    {
        var (way, looks, lean) = (new OwnWay(new(0, 0, 35), Quaternion.Identity), new OwnLooks(), new OwnLean());
        for (var i = 0; i < 90; i++)
        {
            var order = way.Step(Step, OwnWayTests.Keys(1, yaw: i < 30 ? 0 : 90), true, null, out _);
            _ = looks.Step(Step, way, null, false);
            lean.Step(Step, way.LeanAsked, order.Bank, way.LeanRolls, null, looks.Whipping);
            var (turn, climb) = looks.Numbers(Step, order, way, lean.Turn);
            Assert.True(turn is >= -1 and <= 1 && climb is >= -2 and <= 1);
            if (i is > 31 and < 40) Assert.True(turn > OwnLean.Shape(order.Bank) + 0.03, $"{i}: {turn} {order.Bank}");
        }
    }

    /// <summary>Held out in a turn her wings are far from where the throw to the other side begins, and ease into it; from the level they are nearly there.</summary>
    [Theory]
    [InlineData(1), InlineData(-1)]
    public void FromSideToSideHerWingsEaseIntoTheThrow(int side)
    {
        var (way, looks, lean, throws) = (new OwnWay(new(0, 0, 26), Quaternion.Identity), new OwnLooks(), new OwnLean(), new List<(OwnLook? From, string To)>());
        Fly(8, 0);
        for (var i = 0; i < 300 && looks.Look != OwnLook.Glide; i++) Fly(Step, 0);
        Fly(4, side);
        Fly(1, -side);
        var (there, back) = side > 0 ? ("ride_whip_right", "ride_whip_left_high") : ("ride_whip_left", "ride_whip_right_high");
        Assert.Equal<(OwnLook?, string)>([(OwnLook.Glide, there), (OwnLook.Glide, back)], throws);

        void Fly(double seconds, double to)
        {
            for (var end = seconds - 1e-9; end > 0; end -= Step)
            {
                (way.Opens, way.Late, way.Still) = (looks.Opens, looks.Late, looks.Rests);
                var (from, order) = (looks.Look, way.Step(Step, OwnWayTests.Keys(1, to), true, null, out _));
                if (looks.Step(Step, way, null, false) && looks.Look is OwnLook.WhipLeft or OwnLook.WhipRight && looks.Clip.Shown != throws.LastOrDefault().To) throws.Add((from, looks.Clip.Shown));
                lean.Step(Step, way.LeanAsked, order.Bank, way.LeanRolls, null, looks.Whipping);
                _ = looks.Numbers(Step, order, way, lean.Turn);
            }
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void WhateverIsPressedNoClipFlickers(int seed)
    {
        var random = new Random(seed);
        var show = Quick();
        var began = new Dictionary<int, double>();
        for (var i = 0; i < 200; i++)
        {
            show.Fly(0.1 + random.NextDouble() * 1.5, Keys(random.Next(-1, 2), random.Next(2) == 0, random.Next(5) == 0, random.Next(8) == 0 ? 1 : 0, random.NextDouble() * 140 - 80), random.Next(3) == 0);
            began.TryAdd(show.Played.Count, show.Clock);
        }
        // On the average a clip is seen for longer than half a second, and the jet never burns without a clip that has a flame.
        Assert.True(show.Clock / show.Played.Count > 0.5, $"{show.Played.Count} clips in {show.Clock:0} s");
        Assert.True(!show.Looks.Burns || show.Looks.Lights);
    }
}
