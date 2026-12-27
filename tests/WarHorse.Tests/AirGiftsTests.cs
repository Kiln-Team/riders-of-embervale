// SPDX-License-Identifier: MIT
using System.Globalization;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the gifts of a pegasus are worth in the air (gifts.air in its file, <see cref="AirShares"/>): each counts there, the average one flies as it always did, and it stays a trade for the best too.</summary>
public sealed class AirGiftsTests
{
    private static Mount Its => Mounts.Of("pegasus");
    private static Wings Wings => Its.Air!.Wings;
    private static readonly HorseGifts Middle = HorseGifts.Average with { Flight = 0.5 }, Poor = new(0, 0, 0, 0, 0, 0, 0.01), Best = new(1, 1, 1, 1, 1, 1, 1);
    private static HorseNumbers Of(HorseGifts gifts) => HorseNumbers.Of(gifts, Its);

    private static void Writes(string file, string text)
    {
        if (Environment.GetEnvironmentVariable("WARHORSE_FREEZE") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, file), text);
    }

    // ------------------------------------------------------------------------------------------------- the average one

    /// <summary>How it flies is finished. An average one, and one from before there were gifts, flies by the very same numbers, whatever the ranges are.</summary>
    [Fact]
    public void AnAverageOneFliesAsItAlwaysDid()
    {
        Assert.Equal(HorseNumbers.Average, Of(Middle));
        Assert.Same(Wings, Wings.Of(Of(Middle)));
        Assert.Same(Wings, Wings.Of(null));
        Assert.Same(Wings, Wings.Of(HorseNumbers.Of(null, Its)));
        // Nor does what counts on the ground alone.
        Assert.Same(Wings, Wings.Of(Of(Middle with { Health = 1, Stamina = 0 })));
    }

    /// <summary>What a gift doesn't change is as it is for everybody: a number that is added to <see cref="Wings"/> and has to differ is named here.</summary>
    [Fact]
    public void OnlyTheseNumbersAreItsOwn()
    {
        string[] own = ["Powered", "Boosted", "AirPays", "Fastest", "HoldsFrom", "HoldsAt", "Turns", "TightTurns", "RollWait", "LeapMetres", "ClimbOutAt", "BeatMetres", "BeatTakes", "BoostThrust", "Stroke", "ClimbCosts", "BoostClimbCosts", "Carries"];
        var (all, best) = (typeof(Wings).GetProperties(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic), Wings.Of(Of(Best)));
        static string Said(object? value) => value is (double, double)[] rows ? string.Join(' ', rows) : Convert.ToString(value, CultureInfo.InvariantCulture)!;
        Assert.Equal(own.Order(), all.Where(one => Said(one.GetValue(Wings)) != Said(one.GetValue(best))).Select(one => one.Name).Order());
    }

    // -------------------------------------------------------------------------------------------------- what each is worth

    private static Air Flown(HorseGifts? own, double from = 20, double pitch = WarHorse.Wings.LevelLook) => new(from, own: own) { Pitch = pitch };
    private static double Boosted(HorseGifts? own) => Flown(own).Fly(15, 1, sprint: true).Last.Speed;
    private static double Dived(HorseGifts? own) => Flown(own, pitch: -70).Fly(9).Last.Speed;

    [Fact]
    public void ItsSpeedIsItsTopSpeed()
    {
        var its = Its.Gifts.Air!;
        foreach (var (gift, share, dive) in new[] { (0.0, its.Speed.Least, its.Dive.Least), (1.0, its.Speed.Most, its.Dive.Most) })
        {
            var own = Middle with { Speed = gift };
            Assert.Equal(share, Boosted(own) / Boosted(null), 0.02);
            Assert.Equal(dive, Dived(own) / Dived(null), 0.02);
        }
        Assert.Equal(Boosted(null), Boosted(Middle with { Flight = 1, Jump = 1, Turning = 1 }), 0.01);
    }

    [Fact]
    public void ItsStaminaIsHowLongItStaysUp()
    {
        double Lasts(double gift)
        {
            var air = Flown(Middle with { Stamina = gift });
            return air.Until(row => row.Spent, 200, 1, sprint: true);
        }
        Assert.Equal(1.5, Lasts(1) / Lasts(0.5), 0.05);
        Assert.Equal(0.7, Lasts(0) / Lasts(0.5), 0.05);
        // And nothing else is: a fast one doesn't pay for its speed with its breath, but for the few seconds it takes to get there.
        double All(HorseGifts gifts) => Flown(gifts).Until(row => row.Spent, 200, 1, sprint: true);
        Assert.Equal(1, All(Middle with { Speed = 1 }) / All(Middle), 0.08);
        Assert.Equal(1, All(Middle with { Speed = 0 }) / All(Middle), 0.08);
        Assert.Equal(1.5, All(Best) / All(Middle), 0.08);
        Assert.Equal(0.7, All(Poor) / All(Middle), 0.05);
    }

    [Theory]
    [InlineData(1, 1.15)]
    [InlineData(0, 0.85)]
    public void ItsTurningIsHowTightItTurnsAndHowSoonItRollsAgain(double gift, double times)
    {
        double Turns(double turning) => Flown(Middle with { Turning = turning }, 24).Fly(0.5, side: 1).Last.Turn;
        Assert.Equal(times, Turns(gift) / Turns(0.5), 0.03);
        Assert.Equal(1 / times, Wings.Of(Of(Middle with { Turning = gift })).RollWait / Wings.RollWait, 1e-9);
    }

    [Fact]
    public void ItsJumpIsHowHighABeatAndATakeOffCarryIt()
    {
        double Beat(double jump)
        {
            Air one = Flown(Middle with { Jump = jump }, 14), other = Flown(Middle with { Jump = jump }, 14);
            return one.Fly(1.5, beat: true).Last.Y - other.Fly(1.5).Last.Y;
        }
        double Off(double jump)
        {
            var wings = Wings.Of(Of(Middle with { Jump = jump }));
            var flying = new Flying(Wings, Of(Middle with { Jump = jump }));
            flying.Take(0, 12, 0, wings.ClimbOut, wings.LeapMetres);
            var up = 0.0;
            for (var i = 0; i < 120; i++)
            {
                flying.Step(new AirStep(1 / 60.0, new AirWish(0, 0, false, false, false, 0, null, WarHorse.Wings.LevelLook), true));
                up += flying.Velocity.Y / 60;
            }
            return up;
        }
        Assert.Equal(1.25, Beat(1) / Beat(0.5), 0.05);
        Assert.Equal(0.85, Beat(0) / Beat(0.5), 0.05);
        // A beat that lifts more takes as much more.
        Assert.All(new[] { 0, 0.5, 1 }, jump => Assert.Equal(Wings.BeatMetres, Wings.Of(Of(Middle with { Jump = jump })) is var its ? its.BeatMetres / its.BeatTakes : 0, 1e-9));
        Assert.InRange(Off(1) / Off(0.5), 1.15, 1.3);
        Assert.InRange(Off(0) / Off(0.5), 0.8, 0.9);
    }

    [Fact]
    public void ItsStrengthIsHowSoonABoostIsAtItsTop()
    {
        double Takes(double strength) => Flown(Middle with { Strength = strength }, 14).Until(row => row.Speed > 28, 20, 1, sprint: true);
        Assert.True(Takes(1) < Takes(0.5) * 0.9 && Takes(0) > Takes(0.5) * 1.1, $"{Takes(0):0.00} {Takes(0.5):0.00} {Takes(1):0.00}");
        Assert.Equal(Boosted(null), Boosted(Middle with { Strength = 1 }), 0.2);
    }

    [Fact]
    public void ItsFlightIsHowWellItClimbsAndHowFarItGlides()
    {
        double Climbs(double flight) => Flown(Middle with { Flight = flight }, 24, 45).Fly(8, 1, sprint: true).Last.Up;
        double Glides(double flight)
        {
            var air = Flown(Middle with { Flight = flight }, 14);
            air.Until(row => row.Y <= 400, 400);
            return air.Last.At.Z;
        }
        Assert.True(Climbs(1) > Climbs(0.5) + 1 && Climbs(0.01) < Climbs(0.5) - 1);
        Assert.Equal(1.25, Glides(1) / Glides(0.5), 0.05);
        Assert.Equal(0.8, Glides(0.01) / Glides(0.5), 0.05);
    }

    // ------------------------------------------------------------------------------------------------------- all together

    private static readonly (string Name, HorseGifts Gifts)[] Three = [("poor", Poor), ("average", Middle), ("legendary", Best)];

    /// <summary>The table for whoever sets the ranges (WARHORSE_FREEZE=folder writes it). In every column the better one is better.</summary>
    [Fact]
    public void PoorAverageAndLegendary()
    {
        var text = new System.Text.StringBuilder("| | on its power | boosted | dive | s on a bar, boosting level | m up on a bar | climbs m/s | glides from 100 m | s for a full turn at 24 m/s | a beat, m | 14 to 28 m/s, s |\n|---|---|---|---|---|---|---|---|---|---|---|\n");
        List<double[]> rows = [];
        foreach (var (name, gifts) in Three)
        {
            var wings = Wings.Of(Of(gifts));
            var level = Flown(gifts);
            var lasts = level.Until(row => row.Spent, 200, 1, sprint: true);
            var up = Flown(gifts, 24, 45);
            up.Until(row => row.Spent, 200, 1, sprint: true);
            var climbs = Flown(gifts, 24, 45).Fly(8, 1, sprint: true).Last.Up;
            var glides = Flown(gifts, 14);
            glides.Until(row => row.Y <= 400, 400);
            var turn = 360 / WarHorse.Wings.At(wings.TightTurns, 24);
            var push = Flown(gifts, 14).Until(row => row.Speed > Math.Min(28, wings.Boosted * 0.97), 20, 1, sprint: true);
            double[] row = [wings.Powered, Boosted(gifts), Dived(gifts), lasts, up.Last.Y - 500, climbs, glides.Last.At.Z, turn, wings.BeatMetres, push];
            rows.Add(row);
            text.Append($"| {name} | {string.Join(" | ", row.Select(number => number.ToString("0.0", CultureInfo.InvariantCulture)))} |\n");
        }
        Writes("air-gifts.md", text.ToString());
        for (var column = 0; column < rows[0].Length; column++)
        {
            var sign = column is 7 or 9 ? -1 : 1;
            Assert.True(rows[0][column] * sign < rows[1][column] * sign && rows[1][column] * sign < rows[2][column] * sign, $"column {column + 1}\n{text}");
        }
    }

    /// <summary>"It should be possible to fly forever, but not super easy": whoever only holds Sprint and forward runs dry, the best one just later, and whoever does nothing sinks.</summary>
    [Fact]
    public void NobodyStaysUpWithoutFlyingWell()
    {
        foreach (var (name, gifts) in Three)
            foreach (var toll in new[] { Wings.Normal, Wings.Demanding })
            {
                Air held = Flown(gifts), idle = Flown(gifts, 14);
                (held.Wings.Toll, idle.Wings.Toll) = (toll, toll);
                Assert.True(held.Until(row => row.Spent, 200, 1, sprint: true) < 70, name);
                idle.Fly(30);
                Assert.True(idle.Last.Y < 480, $"{name}: {idle.Last.Y:0}");
            }
    }

    /// <summary>The trade stays one: with the best wings there are the search of <see cref="FlyingTests.NothingIsHadForNothing"/> finds no more than with the average ones. Only a better stamina has more to
    /// spend, a longer bar that also comes back faster. That is what it is for, and it was so before the other gifts counted up there.</summary>
    [Theory]
    [InlineData(1, 2.5, 5)]
    [InlineData(2, 9, 7)]
    public void ForTheBestItIsATradeToo(int seed, double longest, int looks)
    {
        var own = Of(Best with { Stamina = 0.5 });
        foreach (var (toll, most) in new[] { (Wings.Normal, 9), (Wings.Demanding, 1.8) })
        {
            var (best, how) = FlyingTests.Search(seed, longest, looks, toll, 14, own: own);
            Assert.True(best < most, how);
        }
    }

    /// <summary>However slow or fast it is: no step of its way is a jerk, and its looks change no more often than the average one's.</summary>
    [Fact]
    public void NoneOfThemJerksOrFlickers()
    {
        static (double Hardest, int Looks, string Said) Fly(HorseGifts gifts)
        {
            var numbers = Of(gifts);
            var (flying, show, wind) = (new Flying(Wings, numbers), new AirShow(Its.Air!.Looks), new HorseWind(Its.Gaits));
            var rules = WindRules.Of(new HorseRules(), numbers);
            flying.Take(0, 14, 0, 0);
            show.Take(AirLook.Glide, 0, 0);
            var (hardest, looks, before, was, said) = (0.0, 0, flying.Velocity, show.Look, "");
            // Level, up, down a little, down steeply, out of it, round, let go: a boost held the whole time but at the end.
            foreach (var (seconds, pitch, side, sprint) in new[] { (12.0, -6.0, 0.0, true), (6, 40, 0, true), (6, -6, 0, true), (6, -18, 0, true), (6, -25, 0, true), (4, -70, 0, true), (8, -6, 0, true), (6, -6, 1, true), (10, -6, 0, false), (3, -20, 0, false), (8, -6, 0, false) })
                for (var i = 0; i < seconds * 30; i++)
                {
                    var wish = new AirWish(sprint ? 1 : 0, side, sprint, false, false, 0, null, pitch);
                    wind.Fly(1 / 30.0, flying.Step(new AirStep(1 / 30.0, wish, !wind.Spent, false, wind.Share)), rules, flying.Toll.Back);
                    show.Fly(1 / 30.0, flying, wish, 0, false);
                    hardest = Math.Max(hardest, (flying.Velocity - before).Length() * 30);
                    before = flying.Velocity;
                    if (show.Look == was) continue;
                    (looks, was) = (looks + 1, show.Look);
                    said += $" {show.Look}@{flying.Speed:0}";
                }
            return (hardest, looks, said);
        }
        var middle = Fly(Middle);
        Writes("air-looks.txt", string.Join('\n', Three.Select(one => $"{one.Name}: {Fly(one.Gifts)}")));
        foreach (var gifts in new[] { Poor, Best, Middle with { Speed = 0 }, Middle with { Speed = 1 }, Poor with { Speed = 1 }, Best with { Speed = 0 }, Middle with { Strength = 1 }, Middle with { Flight = 0.01 } })
        {
            var one = Fly(gifts);
            Assert.True(one.Hardest < middle.Hardest * 1.3 && one.Looks <= middle.Looks + 4, $"{gifts}: {one.Hardest:0.0} m/s², {one.Looks} looks{one.Said}\naverage: {middle.Hardest:0.0} m/s², {middle.Looks} looks{middle.Said}");
        }
    }

    /// <summary>Out of the fastest dive there is it can still run off its speed on the ground.</summary>
    [Fact]
    public void TheFastestOneStillLands()
    {
        var best = Wings.Of(Of(Best));
        Assert.True((best.Fastest - best.TouchDownTo) / best.TouchDownBrake < Flight.SetsDownFor - 1);
    }

    [Theory]
    [InlineData("speed", "[1.1, 1.2]")]
    [InlineData("glide", "[0, 1.2]")]
    [InlineData("climb", "null")]
    public void AWrongRangeIsRefused(string name, string range)
    {
        var file = System.Text.Json.Nodes.JsonNode.Parse(Mounts.Files()["pegasus"])!;
        file["gifts"]!["air"]![name] = System.Text.Json.Nodes.JsonNode.Parse(range);
        using var broken = Mounts.With("pegasus", file.ToJsonString());
        Assert.Contains($"gifts.air.{name}", Assert.Single(Mounts.Faults));
    }
}
