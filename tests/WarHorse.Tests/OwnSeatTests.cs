// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>How the rider of a tamed dragon moves with her in the air.</summary>
public sealed class OwnSeatTests
{
    private const double Step = 1 / 30.0;

    private sealed class Flight
    {
        internal readonly OwnWay Way = new(new(0, 0, 26), Quaternion.Identity);
        internal readonly OwnLooks Looks = new();
        internal readonly OwnSeat Seat = new();
        /// <summary>What she shows and what they do, and when each began.</summary>
        internal readonly List<(double At, string Clip)> Hers = [];
        internal readonly List<(double At, RidePose Pose, bool Again)> Theirs = [(0, RidePose.Sits, false)];
        internal double Clock;
        internal bool Armed;

        internal Flight Fly(double seconds, AirWish wish, bool fires = false, AirMet? met = null)
        {
            var first = true;
            for (var end = Clock + seconds; Clock < end - 1e-9; Clock += Step)
            {
                (Way.Opens, Way.Late, Way.Still) = (Looks.Opens, Looks.Late, Looks.Rests);
                var order = Way.Step(Step, first ? wish : wish with { Beats = false, Rolls = 0 }, true, null, out _, first ? met : null);
                first = false;
                var began = Looks.Step(Step, Way, null, fires);
                if (began) Hers.Add((Clock, Looks.Clip.Name));
                var shows = Seat.Step(Step, Looks, Way, began, order.Bank, Armed);
                if (shows != (Theirs[^1].Pose, Theirs[^1].Again)) Theirs.Add((Clock, shows.Pose, shows.Again));
            }
            return this;
        }

        internal double Began(string clip) => Hers.Last(h => h.Clip == clip).At;
        internal double Began(RidePose pose) => Theirs.Last(t => t.Pose == pose).At;
        internal string Told => string.Join(" ", Theirs.Select(t => t.Pose + (t.Again ? "+" : "")));
    }

    private static AirWish Keys(double forward = 0, double side = 0, bool sprint = false, bool beats = false, int rolls = 0, double pitch = Wings.LevelLook) => OwnWayTests.Keys(forward, side, sprint, beats, false, rolls, 0, pitch);

    /// <summary>Theirs begins in the step in which hers does, lasts as long as it was made, and then they sit again.</summary>
    [Fact]
    public void EachAnswerOfHersHasOneOfTheirsInTheSameStep()
    {
        foreach (var (wish, clip, pose) in new[] { (Keys(beats: true), "ride_flap", RidePose.Lifts), (Keys(rolls: 1), "ride_roll_right", RidePose.GoesOverRight), (Keys(rolls: -1), "ride_roll_left", RidePose.GoesOverLeft), (Keys(-1), "ride_brake", RidePose.Brakes) })
        {
            var flight = new Flight().Fly(3, Keys()).Fly(0.3, wish).Fly(6, Keys());
            Assert.Equal(flight.Began(clip), flight.Began(pose), 1e-6);
            var (at, after) = (flight.Began(pose), flight.Theirs[flight.Theirs.FindIndex(t => t.Pose == pose) + 1]);
            Assert.Equal((RidePose.Sits, false), (after.Pose, after.Again));
            Assert.InRange(after.At - at, OwnSeat.Lasts(pose) - Step, OwnSeat.Lasts(pose) + Step + (pose == RidePose.Brakes ? 0 : 0.7));
            Assert.Equal($"Sits {pose} Sits", flight.Told);
        }
    }

    [Fact]
    public void ABoostTakesThemDownOnHerNeckAndTheyStayThere()
    {
        var flight = new Flight().Fly(3, Keys()).Fly(6, Keys(1, sprint: true));
        Assert.Equal(flight.Began("ride_surge"), flight.Began(RidePose.Goes), 1e-6);
        Assert.Equal("Sits Goes Low", flight.Told);
        Assert.Equal(OwnSeat.Lasts(RidePose.Goes), flight.Began(RidePose.Low) - flight.Began(RidePose.Goes), 1.5 * Step);
    }

    /// <summary>The wind of her speed keeps them down, until she is well slower: one speed alone never makes them go up and down.</summary>
    [Fact]
    public void AtSpeedTheyCrouch()
    {
        var (seat, looks) = (new OwnSeat(), new OwnLooks());
        looks.GoesOn(DragonClips.Glide, 0);
        RidePose At(double speed) => seat.Step(Step, looks, new OwnWay(new(0, 0, (float)speed), Quaternion.Identity), false, 0, false).Pose;
        Assert.Equal([RidePose.Sits, RidePose.Sits, RidePose.Low, RidePose.Low, RidePose.Low, RidePose.Sits, RidePose.Sits],
            new double[] { OwnNumbers.Glides, 47, 49, 47, 43, 41, 47 }.Select(At));
        Assert.True(OwnSeat.CrouchesUntil > OwnNumbers.Works && OwnSeat.CrouchesFrom < OwnNumbers.Boosts);
        // Close over the ground they duck at any speed.
        RidePose Low(double low) => seat.Step(Step, looks, new OwnWay(new(0, 0, 30), Quaternion.Identity), false, 0, false, low).Pose;
        Assert.Equal([RidePose.Sits, RidePose.Low, RidePose.Low, RidePose.Sits, RidePose.Sits], new[] { 0.5, 0.7, 0.4, 0.2, 0.5 }.Select(Low));
    }

    /// <summary>At the bottom of a beat her wings have to come up first: they wait for that with her, and stay as they were until then.</summary>
    [Fact]
    public void OutOfTheBottomOfABeatTheyWaitForHerWings()
    {
        var waited = 0;
        for (var more = 0.0; more < 8.8; more += 0.17)
        {
            var flight = new Flight().Fly(6 + more, Keys(1)).Fly(4, Keys(1, beats: true));
            var clip = flight.Hers.Last(h => h.Clip.StartsWith("ride_flap", StringComparison.Ordinal)).Clip;
            var (hers, theirs) = (flight.Began(clip), flight.Began(RidePose.Lifts));
            if (clip == "ride_flap") Assert.Equal(hers, theirs, 1e-6);
            else
            {
                waited++;
                Assert.InRange(theirs - hers, 0.26 - Step, 0.28 + Step);
            }
            Assert.Equal("Sits Lifts Sits", flight.Told);
        }
        Assert.InRange(waited, 1, 20);
    }

    /// <summary>One stroke after the other: each of theirs begins from its first picture, by the other state of the two.</summary>
    [Fact]
    public void OneStrokeAfterTheOtherIsFeltEachTime()
    {
        var flight = new Flight().Fly(3, Keys());
        for (var i = 0; i < 4; i++) flight.Fly(1.7, Keys(beats: true));
        flight.Fly(5, Keys());
        Assert.Equal("Sits Lifts Lifts+ Lifts Lifts+ Sits", flight.Told);
        Assert.Equal(flight.Hers.Where(h => h.Clip.StartsWith("ride_flap", StringComparison.Ordinal)).Select(h => h.At), flight.Theirs.Where(t => t.Pose == RidePose.Lifts).Select(t => t.At));
    }

    [Fact]
    public void InADiveTheyLieLowAndThePullOutPressesThem()
    {
        // Out of it they still have all of its speed, and stay down in that wind until she has glided it off.
        var flight = new Flight().Fly(3, Keys()).Fly(4, Keys(pitch: -60)).Fly(16, Keys());
        Assert.Equal("Sits Low Pulls Low Sits", flight.Told);
        Assert.Equal(flight.Hers.Last(h => h.Clip is "ride_unfold" or "ride_burst").At, flight.Began(RidePose.Pulls), 1e-6);
        // A stroke that was just begun ends where she shuts her wings.
        flight = new Flight().Fly(3, Keys()).Fly(0.5, Keys(beats: true)).Fly(4, Keys(pitch: -60));
        Assert.Equal("Sits Lifts Low", flight.Told);
        Assert.InRange(flight.Began(RidePose.Low) - flight.Began("ride_tuck"), -1e-6, Step + 1e-6);
    }

    /// <summary>Into a hard turn they lean, and a hand that trembles at the edge of it moves nothing.</summary>
    [Fact]
    public void TheyLeanIntoAHardTurn()
    {
        foreach (var (side, pose) in new[] { (1, RidePose.LeansInRight), (-1, RidePose.LeansInLeft) })
        {
            var flight = new Flight().Fly(3, Keys(1)).Fly(4.5, Keys(1, side)).Fly(5, Keys(1));
            Assert.Equal($"Sits {pose} Sits", flight.Told);
        }
        var (seat, looks, way) = (new OwnSeat(), new OwnLooks(), new OwnWay(new(0, 0, 26), Quaternion.Identity));
        looks.GoesOn(DragonClips.Glide, 0);
        RidePose At(double bank) => seat.Step(Step, looks, way, false, bank, false).Pose;
        Assert.Equal([RidePose.Sits, RidePose.LeansInRight, RidePose.LeansInRight, RidePose.Sits, RidePose.Sits, RidePose.LeansInLeft, RidePose.LeansInLeft, RidePose.LeansInRight],
            new double[] { 39, 41, 31, 29, 39, -41, -31, 45 }.Select(At));
    }

    /// <summary>A weapon that is up goes first: nothing of hers takes it down, and afterwards they sit as she flies then.</summary>
    [Fact]
    public void WithABowUpTheyStayAsTheyAre()
    {
        var flight = new Flight().Fly(3, Keys());
        flight.Armed = true;
        flight.Fly(1, Keys(beats: true)).Fly(3, Keys(rolls: 1)).Fly(3, Keys(1, 1)).Fly(4, Keys(1, sprint: true));
        Assert.Equal("Sits", flight.Told);
        flight.Armed = false;
        flight.Fly(1, Keys(1, sprint: true));
        Assert.Equal("Sits Low", flight.Told);
        // Drawn in the middle of an answer: that pose stays, and doesn't begin again.
        flight = new Flight().Fly(3, Keys()).Fly(0.5, Keys(beats: true));
        flight.Armed = true;
        flight.Fly(5, Keys());
        Assert.Equal("Sits Lifts", flight.Told);
        flight.Armed = false;
        Assert.Equal("Sits Lifts Sits", flight.Fly(1, Keys()).Told);
    }

    /// <summary>The clips are as long as the seat takes them for, play once, and only leaning goes on and on.</summary>
    [Fact]
    public void TheirClipsAreAsLongAsTheSeatTakesThemFor()
    {
        using var file = File.OpenRead(Path.Combine(AssetAndProjectTests.RepoRoot, "models", "dragon-rider-clips.glb"));
        using var reader = new BinaryReader(file);
        _ = reader.ReadBytes(12);
        var json = reader.ReadBytes(reader.ReadInt32() + 4)[4..];
        var glb = JsonDocument.Parse(json).RootElement;
        var recipe = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "assets", "cook.json"))).RootElement;
        var step = recipe.GetProperty("steps").EnumerateArray().Single(s => s.TryGetProperty("skeleton", out var k) && k.GetString() == "@dragon_rider_skeleton").GetProperty("clips");
        double Seconds(string name) => glb.GetProperty("animations").EnumerateArray().Single(a => a.GetProperty("name").GetString() == name).GetProperty("samplers").EnumerateArray()
            .Max(s => glb.GetProperty("accessors")[s.GetProperty("input").GetInt32()].GetProperty("max")[0].GetDouble());
        foreach (var pose in Enum.GetValues<RidePose>().Where(p => p >= RidePose.Goes))
        {
            var clip = step.GetProperty("dragonrider." + DragonPoses.Of(pose)[DragonPoses.Prefix.Length..]);
            Assert.Equal(pose is RidePose.LeansInLeft or RidePose.LeansInRight or RidePose.Rides, clip.GetProperty("loop").GetBoolean());
            if (OwnSeat.Lasts(pose) > 0) Assert.Equal(OwnSeat.Lasts(pose), Seconds(clip.GetProperty("animation").GetString()!), 0.02);
        }
        // On the ground none is over before what she does: they would sit there in its last picture.
        foreach (var (pose, hers) in new[]
        {
            (RidePose.LiesDown, OwnGround.LieIn.Seconds + OwnNumbers.LiesFrom), (RidePose.GetsUp, OwnGround.Ridden.LieOut.Seconds - OwnNumbers.GetsUpFrom),
            (RidePose.Wakes, HuntClips.DazedOut.Seconds - (ClimbsOnWay.ClipLasts - ClimbsOnWay.SitsAt)), (RidePose.TakesOff, OwnGround.RiddenTakesOff.Seconds + OwnNumbers.RiddenRisesIn),
        }) Assert.InRange(Seconds(step.GetProperty("dragonrider." + DragonPoses.Of(pose)[DragonPoses.Prefix.Length..]).GetProperty("animation").GetString()!), hers - 0.02, hers + 1);
        // Down from her, on both sides.
        foreach (var side in (MountSide[])[MountSide.Left, MountSide.Right])
        {
            var clip = step.GetProperty("dragonrider." + ClimbsOffWay.ClipOf(side)[DragonPoses.Prefix.Length..]);
            Assert.False(clip.GetProperty("loop").GetBoolean());
            Assert.Equal(ClimbsOffWay.ClipLasts, Seconds(clip.GetProperty("animation").GetString()!), 0.02);
        }
    }

    /// <summary>Whatever she does, she never leaves them in an answer that is over.</summary>
    [Fact]
    public void AfterAMinuteOfKeysTheyAreBackInTheSeat()
    {
        var chance = new Random(8);
        for (var i = 0; i < 40; i++)
        {
            var flight = new Flight();
            for (var k = 0; k < 40; k++)
                flight.Fly(0.1 + 2 * chance.NextDouble(), Keys(chance.Next(-1, 2), chance.Next(-1, 2), chance.Next(3) == 0, chance.Next(3) == 0, chance.Next(8) == 0 ? chance.Next(2) * 2 - 1 : 0, chance.Next(4) == 0 ? -60 : Wings.LevelLook), chance.Next(4) == 0);
            Assert.Equal(RidePose.Sits, flight.Fly(8, Keys()).Theirs[^1].Pose);
            Assert.All(flight.Theirs.Zip(flight.Theirs.Skip(1)), t => Assert.True(OwnSeat.Lasts(t.First.Pose) is var lasts && (lasts == 0 || t.Second.At - t.First.At < lasts + 1), $"{t.First} {t.Second}"));
        }
    }
}
