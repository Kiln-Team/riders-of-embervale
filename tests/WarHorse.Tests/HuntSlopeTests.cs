// SPDX-License-Identifier: MIT
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The way into her charge that was drawn as one movement (out/dragon/rage/feet/FOR-CODE.md): she falls, comes down along a slope until her first foot tears the ground, and goes on out of that very picture; and in her crater
/// she lies braced on its edge, for as long as before.</summary>
public sealed class HuntSlopeTests
{
    private const string Charges = "rage_charge", ChargesOn = "rage_charge_land";

    /// <param name="flies">She charges out of a flight, as when her storm found no place, when somebody asks for it by command, or when she has torn herself free. Else it is as in every other fight: straight down out of her storm.</param>
    private static FakeHunt Charging(ulong seed, double step, bool flies, params HuntSolid[] trees)
    {
        var (hunt, _) = HuntAirTests.Up(seed, flies ? 1 : 2, step, new() { Stands = trees });
        if (flies) Assert.Equal(HuntDo.Next, hunt.Mind.Order(new(HuntBlow.None, HuntAct.Dive), FakeHunt.Ada));
        hunt.Until(h => h.Mind.Charged >= 0, 150);
        Assert.True(hunt.Mind.Charged >= 0, $"seed {seed}: no charge");
        hunt.For(0.5);
        return hunt;
    }

    private static string Told(FakeHunt hunt) => string.Join(' ', hunt.Played.TakeLast(8).Select(p => $"{p.At:0.00}:{p.Clip.Name}")) + " | " + string.Join(" / ", hunt.Log.TakeLast(4).Select(l => $"{l.At:0.0} {l.Line}"));

    /// <summary>Where the clip begins she is as fast as it is, and as high.</summary>
    [Fact]
    public void TheSlopeBeginsWithTheSpeedOfTheClip()
    {
        var (at, comes) = HuntWay.SlopeFrom(Vector3.Zero, Vector3.UnitZ);
        Assert.Equal((12.0, -4.6), (Math.Round(comes.Z, 1), Math.Round(comes.Y, 1)));
        Assert.InRange(at.Y - DragonNumbers.Turns.Y, 8, 10);
        Assert.InRange(at.Z, -20.5f, -17.5f);
        Assert.Equal(DragonTables.Of("rage_land")!.Seconds, HuntWay.SlopesIn, 3);
    }

    /// <summary>All of it in one go, and nothing between; and where her body is, there the picture of the clip has it.</summary>
    /// <param name="jerks">Metres a second in a second: the clip alone has 44 where she brakes, which long steps smooth out; a server of ten steps a second gives her one jerk more as she goes over into it.</param>
    [Theory, InlineData(1 / 30.0, 0.05, 30), InlineData(0.05, 0.2, 50), InlineData(0.1, 0.4, 80)]
    public void SheFallsComesDownAndGoesOnInOneMovement(double step, double off, double jerks)
    {
        var all = new (bool Slopes, double Off, double Jerk, double Falls, string Told)[16];
        Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var hunt = Charging((ulong)i + 1, step, flies: true);
            var played = hunt.Played.ToList();
            var on = played.FindIndex(p => p.Clip == HuntClips.Slopes);
            if (on < 0)
            {
                Assert.True(played[^1].Clip.Name == Charges && played[^2].Clip == HuntClips.FlaresAtOnce, $"seed {i + 1}: {Told(hunt)}");
                all[i] = (false, 0, 0, 0, $"seed {i + 1}: straight down");
                return;
            }
            Assert.True(played.Count == on + 2 && played[on - 1].Clip == HuntClips.Falls && played[on + 1].Clip.Name == ChargesOn, $"seed {i + 1}: {Told(hunt)}");
            var (began, strikes) = (played[on].At, played[on + 1].At);
            Assert.InRange(strikes - began, HuntWay.SlopesIn - 0.001, HuntWay.SlopesIn + 2 * step + 2 * Math.Max(0, step - DragonNumbers.MovesMost) + 0.001);
            var (feet, looks) = (hunt.Mind.Way!.Feet, Vector3.Transform(Vector3.UnitZ, HuntWay.Level(hunt.Mind.Way.Yaw)));
            var way = hunt.Flown.Where(f => f.At > began && f.At < began + HuntWay.SlopesIn).ToList();
            // As in her dive the game has her where the picture will be a step later: by then it is seen.
            double Off((double At, Vector3 Feet, Vector3 Velocity, Quaternion Attitude, HuntPart Part) f) => (f.Feet + Vector3.Transform(DragonNumbers.Turns, f.Attitude) - HuntWay.OnTheSlope(feet, looks, f.At - began + step)).Length();
            var near = hunt.Flown.Where(f => f.At > began - 0.6 && f.At < strikes).ToList();
            var jerk = near.Zip(near.Skip(1), (a, b) => (b.Velocity - a.Velocity).Length() / Math.Max(step, DragonNumbers.MovesMost)).Max();
            all[i] = (true, way.Where(f => f.At > began + 0.4).Max(Off), jerk, began - played[on - 1].At,
                $"seed {i + 1}: off {way.Max(Off):0.00} m at first, then {way.Where(f => f.At > began + 0.4).Max(Off):0.00} m; {jerk:0} m/s2; falls for {began - played[on - 1].At:0.00} s, from {played[on - 2].Clip.Name}; {strikes - began:0.000} s");
        });
        var told = string.Join(" ; ", all.Select(a => a.Told));
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(all.Count(a => a.Slopes) >= all.Length * 3 / 4, told);
        Assert.All(all.Where(a => a.Slopes), a => Assert.True(a.Off <= off && a.Jerk < jerks && a.Falls >= 0.5, told));
    }

    /// <summary>The slope is long and low: where trees stand in its way she comes down over them as before, and charges out of that landing.</summary>
    [Fact]
    public void WhereThereIsNoRoomForItSheComesDownAsBefore()
    {
        var straight = 0;
        List<string> told = [];
        for (ulong seed = 1; seed <= 2; seed++)
        {
            // Round the middle of them, where every slope begins: she comes in over those trees, and only down there they are in her way.
            var all = Charging(seed, 1 / 30.0, flies: true).Hunters.Values;
            var middle = all.Aggregate(Vector3.Zero, (sum, who) => sum + who.At) / all.Count;
            var hunt = Charging(seed, 1 / 30.0, flies: true, [.. Enumerable.Range(0, 24).Select(k => FakeHunt.Tree(middle.X + MathF.Sin(k * MathF.PI / 12) * 36, middle.Z + MathF.Cos(k * MathF.PI / 12) * 36, high: 10))]);
            told.Add($"seed {seed}: {Told(hunt)}");
            var clips = hunt.Played.Select(p => p.Clip).ToList();
            Assert.True(clips[^1].Name == (clips[^2] == HuntClips.Slopes ? ChargesOn : Charges), told[^1]);
            if (clips[^2] == HuntClips.FlaresAtOnce) straight++;
        }
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join('\n', told));
        Assert.True(straight > 0, string.Join('\n', told));
    }

    /// <summary>Out of her storm, over the middle of them, she drops as ever: there is no way for a slope from there.</summary>
    [Fact]
    public void OutOfHerStormSheDropsStraightDown()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var hunt = Charging(seed, 0.05, flies: false);
            Assert.True(hunt.Log.Exists(l => l.Line.Contains("out of where she hangs she drops", StringComparison.Ordinal)), Told(hunt));
            Assert.True(hunt.Played[^1].Clip.Name == Charges && hunt.Played[^2].Clip == HuntClips.FlaresAtOnce, Told(hunt));
        }
    }

    /// <summary>Braced on the edge of her crater she lies there exactly as long as she lay in it before: that is how long everybody can get at her head. Without a crater there is no edge.</summary>
    [Theory, InlineData(1 / 30.0), InlineData(0.05), InlineData(0.1)]
    public void SheLiesInHerCraterAsLongAsBefore(double step)
    {
        var before = HuntClips.BombLand.Seconds + HuntNumbers.StuckRounds * HuntClips.BombStuck.Seconds;
        var (blow, lies, bursts) = HuntClips.InTheCrater(true);
        Assert.Equal(before, blow.Seconds + HuntNumbers.StuckRounds * lies.Seconds, 3);
        Assert.Equal((HuntClips.BombLand, HuntClips.BombStuck, HuntClips.BombOut), HuntClips.InTheCrater(false));
        var hunt = Charging(3, step, flies: false);
        hunt.Until(HuntStage.Loose, 60);
        var clips = hunt.Played.Where(p => p.Clip == blow || p.Clip == lies || p.Clip == bursts || p.Clip == HuntClips.BombLand || p.Clip == HuntClips.BombOut).ToList();
        Assert.Equal([blow, lies, bursts], clips.Select(c => c.Clip));
        Assert.InRange(clips[2].At - clips[0].At, before - 0.001, before + step + 0.001);
    }
}
