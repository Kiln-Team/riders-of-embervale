// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Her great dive by the rules (out/dragon/fight2/DIVE.md): where she digs and where she doesn't, that nobody is hurt while somebody may be watching the film shot, and that she lies in the middle of her own crater.</summary>
public sealed class HuntDiveTests
{
    private static HuntSign? Of(FakeHunt hunt, DragonDoes what, DragonPhase phase) => hunt.Signs.Where(s => s.Sign.What == what && s.Sign.Phase == phase).Select(s => (HuntSign?)s.Sign).LastOrDefault();
    private static double When(FakeHunt hunt, DragonDoes what, DragonPhase phase) => hunt.Signs.Last(s => s.Sign.What == what && s.Sign.Phase == phase).At;
    private static string Log(FakeHunt hunt) => string.Join('\n', hunt.Log.TakeLast(12).Select(l => $"{l.At:0.0} {l.Line}"));

    // ------------------------------------------------------------------------------------------------------ where she digs

    /// <summary>
    /// The owner's trap stood at the edge of an ancient vault, and she had no dive in two fights: the nearest place was spared, and no other was asked. Half the clearing is the vault here. She falls beside it, near to somebody.
    /// </summary>
    [Theory]
    [InlineData(0), InlineData(90), InlineData(200)]
    public void AtTheEdgeOfAVaultSheDivesBesideIt(float side)
    {
        var (out_, near) = (Vector3.Transform(Vector3.UnitZ, HuntWay.Level(side)), new List<double>());
        for (ulong seed = 1; seed <= 6; seed++)
        {
            // The vault's own land begins three metres from the middle of the clearing.
            OwnLand Vault(Vector3 at) => Vector3.Dot(at, out_) > 3 ? OwnLand.Spared : OwnLand.Wild;
            var (hunt, earth) = HuntAirTests.Up(seed, 2, earth: new() { Land = Vault });
            hunt.Until(HuntStage.Loose, 200);
            Assert.True(Of(hunt, DragonDoes.Bomb, DragonPhase.Now) is not null, $"seed {seed}: no dive\n{Log(hunt)}");
            var at = Of(hunt, DragonDoes.Bomb, DragonPhase.Now)!.Value.At;
            // Its middle lies a step behind the place.
            Assert.Contains(earth.Dug, d => d is { Paint: false, Heap: false, Radius: > 7 } && DragonPrey.Flat(d.At - at) < 1.6);
            Assert.All(earth.Dug.Where(d => !d.Paint && !d.Heap), d => Assert.Equal(OwnLand.Wild, Vault(d.At)));
            near.Add(hunt.Hunters.Values.Min(h => DragonPrey.Flat(h.At - at)));
            Assert.Contains(hunt.Log, l => l.Line.StartsWith("her dive: she strikes at "));
            Assert.Contains(hunt.Log, l => l.Line.StartsWith("her dive: the hole at "));
        }
        Assert.True(near.Max() <= 60 && near.Order().ElementAt(3) <= 20, string.Join(' ', near.Select(n => $"{n:0}")));
    }

    /// <summary>
    /// The middle of her hole lies behind the place, so that a place that is good by itself may be refused from every side. Trying out a hole takes a millisecond or two: she doesn't go through all sides of
    /// all places in one step, and comes down on her feet in the end.
    /// </summary>
    [Fact]
    public void WhereEverySideIsRefusedNoStepTriesThemAll()
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var (hunt, earth) = HuntAirTests.Up(seed, 2);
            var places = hunt.Floor!.Places();
            var (now, most, all) = (0, 0, 0);
            earth.Wide = (at, radius) =>
            {
                if (radius is < 7 or > 8 || places.Any(p => DragonPrey.Flat(p - at) < 0.2)) return OwnLand.Wild;
                now++;
                return OwnLand.Spared;
            };
            for (var ends = hunt.Clock + 150; hunt.Mind.Stage == HuntStage.Up && hunt.Clock < ends; hunt.Step()) (now, most, all) = (0, Math.Max(most, now), all + now);
            Assert.True(all > 0 && most <= HuntNumbers.DivePlaces, $"seed {seed}: {most} in one step, {all} in all\n{Log(hunt)}");
            Assert.Null(Of(hunt, DragonDoes.Bomb, DragonPhase.Now));
            Assert.Equal(HuntStage.Loose, hunt.Mind.Stage);
        }
    }

    /// <summary>The log says how deep the hole and the bowl are, also where she strikes at the edge of her own floor: there it said "0.0 m" for a bowl that was there (a fight on December 25).</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheLogSaysHowDeepTheBowlIsHoweverFarOutItLies(bool far)
    {
        var (bowls, outside) = (0, 0);
        for (ulong seed = 1; seed <= 8; seed++)
        {
            // Only at the edge of the clearing, on one side of it, may anything be dug.
            var out_ = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(seed * 90));
            var (hunt, earth) = HuntAirTests.Up(seed, 2, earth: far ? new() { Land = at => Vector3.Dot(at + Vector3.UnitZ * 5, out_) > 25.5f ? OwnLand.Wild : OwnLand.Spared } : new());
            hunt.Until(HuntStage.Loose, 200);
            if (earth.Cut.Count == 0) continue;
            bowls++;
            var line = Assert.Single(hunt.Log, l => l.Line.StartsWith("her dive: the hole at ")).Line;
            if (hunt.Floor!.First(Of(hunt, DragonDoes.Bomb, DragonPhase.Now)!.Value.At - Vector3.Normalize(earth.Cut[0].Low) * 6) is null) outside++;
            var said = System.Text.RegularExpressions.Regex.Match(line, @" is ([\d.]+) m deep, the bowl ([\d.]+) m at 6 m behind her \(([\d.]+) where all of it is there\)");
            Assert.True(said.Success, line);
            var (hole, bowl, whole) = (Number(1), Number(2), Number(3));
            Assert.InRange(hole, HuntGround.DivesAtLeast, 12);
            // Metre by metre it is looked at again: that much it may be off on the bowl's flank.
            Assert.InRange(bowl, whole - 0.4f, whole + 0.4f);
            float Number(int group) => float.Parse(said.Groups[group].Value, System.Globalization.CultureInfo.InvariantCulture);
        }
        Assert.True(bowls >= 3 && (!far || outside >= 2), $"{bowls} bowls, {outside} of them reach out of her floor");
    }

    /// <summary>Nothing may be dug anywhere: she charges herself up and springs all the same, and lands hard. No place on the ground is ever said, and that she would fall from there is taken back; and the log says why.</summary>
    [Fact]
    public void WhereNothingMayBeDugAtAllSheLandsHardAndNoPlaceIsSaid()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, earth) = HuntAirTests.Up(seed, 2, earth: new() { Land = static _ => OwnLand.Spared });
            hunt.Until(HuntStage.Loose, 200);
            Assert.DoesNotContain(hunt.Signs, s => s.Sign.What == DragonDoes.Bomb);
            Assert.Equal([DragonPhase.Sign, DragonPhase.Over], hunt.Said(DragonDoes.Tops));
            Assert.NotNull(Of(hunt, DragonDoes.Leap, DragonPhase.Over));
            Assert.True(hunt.Log.Any(l => l.Line.StartsWith("up there: no dive: ")) && hunt.Log.Any(l => l.Line.Contains(" places: ") && l.Line.Contains("land that is spared")), Log(hunt));
            Assert.DoesNotContain(earth.Dug, d => d is { Paint: false, Heap: false });
        }
    }

    /// <summary>While she climbs somebody builds where she wanted to fall: she takes another place at the top, or comes down on her feet; and neither is a surprise to anybody: all they have heard by then is that she climbs, and that is taken back.</summary>
    [Theory]
    [InlineData(6), InlineData(200)]
    public void WhereSomebodyBuildsWhileSheClimbsSheChangesHerMindAtTheTop(float round)
    {
        var (elsewhere, feet) = (0, 0);
        for (ulong seed = 1; seed <= 5; seed++)
        {
            Vector3? built = null;
            var (hunt, _) = HuntAirTests.Up(seed, 2, earth: new() { Land = at => built is { } house && DragonPrey.Flat(at - house) < round ? OwnLand.Spared : OwnLand.Wild });
            hunt.Until(h => h.Mind.InTheAir == HuntUp.Soars, 170);
            Assert.True(hunt.Mind.InTheAir == HuntUp.Soars, Log(hunt));
            hunt.For(1);
            var meant = built = hunt.Mind.Dives;
            hunt.Until(HuntStage.Loose, 60);
            if (Of(hunt, DragonDoes.Bomb, DragonPhase.Now) is { } blow)
            {
                Assert.True(DragonPrey.Flat(blow.At - meant!.Value) >= round, Log(hunt));
                Assert.True(hunt.Log.Any(l => l.Line.Contains(" instead")), Log(hunt));
                elsewhere++;
            }
            else
            {
                Assert.DoesNotContain(hunt.Signs, s => s.Sign.What == DragonDoes.Bomb);
                Assert.Equal([DragonPhase.Sign, DragonPhase.Over], hunt.Said(DragonDoes.Tops));
                Assert.True(hunt.Log.Any(l => l.Line.StartsWith("up there: no dive after all: ")), Log(hunt));
                Assert.NotNull(Of(hunt, DragonDoes.Leap, DragonPhase.Over));
                feet++;
            }
        }
        Assert.True(round > 100 ? feet == 5 : elsewhere >= 4, $"{elsewhere} elsewhere, {feet} on her feet");
    }

    // ------------------------------------------------------------------------------------------------- nobody is hurt in the shot

    /// <summary>From the first picture of the shot until half a second after the last nothing of hers hurts anybody, whether they have the shot or not: also whoever stands in what burns there. And the place is fixed when their own view is back.</summary>
    [Theory]
    [InlineData(1 / 30.0), InlineData(0.1)]
    public void WhileTheShotRunsNothingHurtsAnybodyAndThePlaceIsFixedWhenItIsOver(double step)
    {
        var burnt = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (hunt, _) = HuntAirTests.Up(seed, 2, step);
            // Bo stands wherever something of hers burns; and as she charges herself up, where her own glow does.
            hunt.Until(h =>
            {
                if (h.Signs.Where(s => s.Sign is { What: DragonDoes.Spit or DragonDoes.Rock, Phase: DragonPhase.Now } && s.At <= h.Clock - 0.3).Select(s => (Vector3?)s.Sign.At).LastOrDefault() is { } fire) h.Put(FakeHunt.Bo, fire);
                if (h.Mind.InTheAir == HuntUp.Charges) h.Put(FakeHunt.Bo, h.Beside(2, 3));
                return h.Mind.Stage == HuntStage.Loose;
            }, 200);
            var (top, sign, blow) = (When(hunt, DragonDoes.Tops, DragonPhase.Now), When(hunt, DragonDoes.Bomb, DragonPhase.Sign), When(hunt, DragonDoes.Bomb, DragonPhase.Now));
            var hits = hunt.Harmed.Select(static h => h.At).ToList();
            var (films, back) = (blow - RageCourse.Films, blow - RageCourse.Back);
            burnt += hits.Count(at => at > films - 2 && at <= films + step);
            Assert.True(!hits.Any(at => at > films + step + 0.01 && at < back + RageCourse.Spares - step), $"seed {seed}: films from {films:0.00}, view back at {back:0.00}; {string.Join(' ', hits.Where(at => at > films - 3 && at < blow).Select(at => $"{at:0.00}"))}");
            // Said before the view is back, never moved again, and six seconds before it is there.
            Assert.InRange(sign - top, HuntNumbers.DiveFixed - 0.01, HuntNumbers.DiveSeen);
            Assert.InRange(blow - top - HuntNumbers.DiveSeen, RageCourse.Back - 0.1, RageCourse.Back + 0.2);
            Assert.Equal(Of(hunt, DragonDoes.Bomb, DragonPhase.Sign)!.Value.At, Of(hunt, DragonDoes.Bomb, DragonPhase.Now)!.Value.At);
            // Whoever stands near sees only fire for two seconds after it: nothing of hers begins before three are over. (What falls out of the sky then has a test of its own.)
            Assert.DoesNotContain(hunt.Signs, s => s.At > blow && s.At < blow + 3 && s.Sign.Phase == DragonPhase.Sign && s.Sign.What is not (DragonDoes.Rock or DragonDoes.RedSky or DragonDoes.Meteor));
            Assert.DoesNotContain(hunt.Harmed, h => h.At > blow + 0.5 && h.At < blow + 3 && h.Harm is { Lingers: false, Blow: not HuntBlow.Rocks });
            // What the sign says of the time is right.
            Assert.InRange(sign + Of(hunt, DragonDoes.Bomb, DragonPhase.Sign)!.Value.Seconds - blow, -0.15, 0.15);
            Assert.InRange(top + Of(hunt, DragonDoes.Tops, DragonPhase.Now)!.Value.Seconds - blow, -0.15, 0.15);
        }
        Assert.True(burnt > 0, "nobody stood in fire just before it");
    }

    /// <summary>
    /// Whoever stands in the very middle of the place as their view comes back, and needs six tenths of a second to see it: running alone they are out of the nine metres her blow kills or throws in, sprinting past the thirteen it
    /// shakes in. Whoever stays where they are is not.
    /// </summary>
    [Theory]
    [InlineData(1 / 30.0), InlineData(0.1)]
    public void OutOfTheVeryMiddleOneGetsAwayFromIt(double step)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, _) = HuntAirTests.Up(seed, 2, step);
            hunt.Until(h => h.Signs.Exists(s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Sign }), 150);
            var (middle, top) = (Of(hunt, DragonDoes.Bomb, DragonPhase.Sign)!.Value.At, When(hunt, DragonDoes.Tops, DragonPhase.Now));
            var way = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(seed * 80));
            foreach (var who in (EntityId[])[FakeHunt.Ada, FakeHunt.Bo, FakeHunt.Cy]) hunt.Put(who, middle);
            hunt.Until(h =>
            {
                if (h.Clock >= top + HuntNumbers.DiveSeen + 0.6)
                {
                    h.Put(FakeHunt.Ada, h.Hunters[FakeHunt.Ada].At + way * (float)(FightPace.Runs * step));
                    h.Put(FakeHunt.Bo, h.Hunters[FakeHunt.Bo].At - way * (float)(FightPace.Sprints * step));
                }
                return h.Signs.Exists(s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
            }, 20);
            var (ran, sprinted) = (DragonPrey.Flat(hunt.Hunters[FakeHunt.Ada].At - middle), DragonPrey.Flat(hunt.Hunters[FakeHunt.Bo].At - middle));
            hunt.For(0.3);
            var hit = hunt.Harmed.Where(static h => !h.Harm.Lingers && h.Harm.Blow == HuntBlow.Bombs).Select(static h => h.Harm.Who).ToHashSet();
            var told = $"seed {seed}: ran {ran:0.0} m, sprinted {sprinted:0.0} m, hit {string.Join(' ', hit)}";
            TestContext.Current.TestOutputHelper?.WriteLine(told);
            Assert.True(ran > HuntNumbers.DiveWide && sprinted > HuntNumbers.DiveShakes && hit.Contains(FakeHunt.Cy) && !hit.Contains(FakeHunt.Bo), told);
        }
    }

    // ------------------------------------------------------------------------------------------------- she lies in the middle

    /// <summary>Metres from her feet ahead to her breast (spine_004) as she strikes, and as she is stuck: out/dragon/dive2/breast.py, in the size of the fight.</summary>
    private const float BreastStrikes = 0.65f, BreastStuck = 0.95f;

    /// <summary>The burnt star lay beside her in the first pictures. Bowl, star and blow have one middle, and that is under her breast, the hole's lies a step behind it; and where her hands come down as she climbs out the ground is whole.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void HerBreastLiesInTheMiddleOfItAllAndTheGroundAheadStaysWhole(bool rolls)
    {
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var (hunt, earth) = HuntAirTests.Up(seed, 2, earth: new(rolls ? static (x, z) => 0.8f * MathF.Sin(x / 6) + 0.6f * MathF.Cos(z / 5) : null));
            hunt.Until(h => Of(h, DragonDoes.Bomb, DragonPhase.Now) is not null, 200);
            var at = Of(hunt, DragonDoes.Bomb, DragonPhase.Now)!.Value.At;
            var ahead = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(hunt.Mind.Way!.Ends));
            Assert.True(DragonPrey.Flat(hunt.Feet + ahead * BreastStrikes - at) <= 2, $"seed {seed}: {DragonPrey.Flat(hunt.Feet + ahead * BreastStrikes - at):0.00} m as she strikes");
            hunt.For(1.2);
            Assert.True(DragonPrey.Flat(hunt.Feet + ahead * BreastStuck - at) <= 0.5, $"seed {seed}: {DragonPrey.Flat(hunt.Feet + ahead * BreastStuck - at):0.00} m as she lies there");
            // What everybody is told of the crater, for the star and the smoke.
            var told = earth.Shown.Last(m => m.What == HuntGroundWord.CraterOpens && m.Size >= 9);
            Assert.True(DragonPrey.Flat(told.At - at) < 0.1, $"seed {seed}: the crater is told {DragonPrey.Flat(told.At - at):0.00} m beside");
            // The deepest place of all that is dug there: the floor is all but flat, so not the first one that is nearly as deep.
            var (deepest, there) = (0f, Vector3.Zero);
            for (var x = -8f; x <= 8; x += 0.25f)
                for (var z = -8f; z <= 8; z += 0.25f)
                    if (earth.Was(at.X + x, at.Z + z) - earth.High(at.X + x, at.Z + z) is var deep && deep > deepest) (deepest, there) = (deep, new(x, 0, z));
            // On the meadow it is as deep as the plan has it. On rolling land the rim of so wide a hole lies far over or under its middle, and it is taken less deep, so that no side of it is higher than GreatWall:
            // 2.25 m at the least here, and the deepest place against the land as it was lies a step further off, where that land was higher.
            Assert.True(there.Length() <= (rolls ? 2.5f : 2) && deepest >= (rolls ? 2.2f : 2.8f), $"seed {seed}: deepest {deepest:0.00} m at {there}");
            // From four and a half metres ahead of the middle on.
            var aside = Vector3.Cross(Vector3.UnitY, ahead);
            foreach (var (on, side) in ((float, float)[])[(4.8f, 0), (5.2f, 1.5f), (5.2f, -1.5f), (7, 3.7f), (7, -3.7f), (8, 0)])
                if (at + ahead * on + aside * side is var spot && !earth.Dug.Any(d => !d.Paint && d.Radius < 4 && DragonPrey.Flat(d.At - spot) < d.Radius + 0.3)) Assert.True(earth.Was(spot.X, spot.Z) - earth.High(spot.X, spot.Z) < 0.1f, $"seed {seed}: dug {on} m ahead, {side} aside");
        }
    }

    /// <summary>Where there is no room for the bowl, or the game cuts none, she has the hole alone: a dive all the same, and it is told how wide it is.</summary>
    [Fact]
    public void WithoutTheBowlSheHasTheHoleAlone()
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var (hunt, earth) = HuntAirTests.Up(seed, 2, earth: new() { NoBowls = true });
            hunt.Until(HuntStage.Loose, 200);
            var at = Of(hunt, DragonDoes.Bomb, DragonPhase.Now)!.Value.At;
            Assert.Contains(earth.Dug, d => d is { Paint: false, Heap: false, Radius: > 7 } && DragonPrey.Flat(d.At - at) < 1.6);
            Assert.Single(earth.Shown, m => m.What == HuntGroundWord.CraterOpens && m.Size >= 9);
            Assert.Contains(earth.Shown, m => m.What == HuntGroundWord.CraterOpens && m.Size == HuntGround.DiveWide && DragonPrey.Flat(m.At - at) < 0.1);
        }
    }

    /// <summary>The game's ground is never quite what was reckoned: a hand's breadth less of a hole doesn't lift her, for it is asked where she lies and not at its side.</summary>
    [Fact]
    public void AHoleALittleLessDeepThanReckonedDoesntLiftHer()
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var (hunt, earth) = HuntAirTests.Up(seed, 2, earth: new() { NoBowls = true });
            hunt.Until(_ => earth.Dug.Exists(static d => d is { Paint: false, Heap: false, Radius: > 7 }), 200);
            var hole = earth.Dug.Find(static d => d is { Paint: false, Heap: false, Radius: > 7 }).At;
            earth.Rises(new(hole.X, hole.Z), 5, 0.06f);
            hunt.For(1.8);
            Assert.InRange(hunt.Mind.Way!.LiesUnder, HuntWay.Lies - 0.02f, HuntWay.Lies + 0.02f);
        }
    }

    /// <summary>A busy server's ground opens late: the first look finds the ground as it was, or a part of the hole. She sinks in as soon as it is there, and isn't left lying over it.</summary>
    [Theory]
    [InlineData(0, 0), InlineData(0, 0.25), InlineData(0.3, 0), InlineData(0.3, 0.25), InlineData(0.6, 0), InlineData(0.6, 0.25), InlineData(0.9, 0), InlineData(0.9, 0.25)]
    public void SheLiesAsDeepAsTheHoleAlsoWhereItOpensLate(double answers, double follows)
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var (hunt, earth) = HuntAirTests.Up(seed, 2, earth: new() { Answers = answers, Follows = follows });
            hunt.Until(h => h.Mind.InTheAir == HuntUp.Stuck && h.Mind.Way!.In >= HuntClips.BombStrikes, 200);
            hunt.Until(h => h.Mind.InTheAir == HuntUp.BreaksOut, 20);
            var way = hunt.Mind.Way!;
            var hole = earth.Dug.FindLast(static d => d is { Paint: false, Heap: false, Radius: > 7 }).At;
            Assert.True(way.LiesUnder >= HuntWay.Lies - 0.15f, FormattableString.Invariant($"seed {seed}: she lies {way.LiesUnder:0.00} deep; the ground is {earth.Was(hole.X, hole.Z) - earth.High(hole.X, hole.Z):0.00} deep in the middle of the hole"));
        }
    }

    /// <summary>Beside a wall the bowl fits only on one side: she takes the turn for it. And where it fits nowhere, whoever sees the blow is told that it is the hole alone.</summary>
    [Theory]
    [InlineData(true), InlineData(false)]
    public void SheTurnsSoThatTheWholeCraterHasRoom(bool room)
    {
        var whole = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            // A great ball is refused wherever it is asked for on that side of the middle, or everywhere.
            var (hunt, earth) = HuntAirTests.Up(seed, 2, earth: new() { Wide = (at, radius) => radius > 10 && (!room || at.X > -2) ? OwnLand.Spared : OwnLand.Wild });
            // They stand a few steps from that wall.
            hunt.Until(h => h.Mind.InTheAir == HuntUp.Charges, 150);
            foreach (var (i, who) in hunt.Hunters.Keys.ToArray().Index()) hunt.Put(who, new(1, 0, 2 * i - 3));
            hunt.Until(HuntStage.Loose, 60);
            var blow = Of(hunt, DragonDoes.Bomb, DragonPhase.Now)!.Value;
            var size = earth.Shown.Last(m => m.What == HuntGroundWord.CraterOpens && m.Size >= 9).Size;
            Assert.Equal(size == 18 ? 1 : HuntMind.HoleAlone, blow.Hard);
            whole += size == 18 ? 1 : 0;
        }
        Assert.True(room ? whole >= 5 : whole == 0, $"{whole} of 6 with the bowl");
    }

    // ------------------------------------------------------------------------------------------------------ at a vault

    /// <summary>A piece of land by its cells: the meadow is 100 m up, and what is under it or on it is said by the test.</summary>
    private static HuntVaults Land(Func<float, float, float, byte?> of, Func<bool>? there = null) => new((x, y, z, side, high, into) =>
    {
        if (there?.Invoke() == false) return false;
        for (var k = 0; k < side; k++)
            for (var j = 0; j < high; j++)
                for (var i = 0; i < side; i++)
                {
                    var (a, b, c) = ((x + i + 0.5f) * HuntVaults.Cell, (y + j + 0.5f) * HuntVaults.Cell, (z + k + 0.5f) * HuntVaults.Cell);
                    into[(k * high + j) * side + i] = of(a, b, c) ?? (byte)(b < 100 ? 3 : 0);
                }
        return true;
    });

    private static VaultSays Asked(HuntVaults vaults, double x, double z, float radius, float deep)
    {
        for (var i = 0; i < 60; i++)
        {
            if (vaults.Says(x, 100 - deep + radius, z, radius) is not VaultSays.NotYet and var says) return says;
            vaults.Step();
        }
        return VaultSays.NotYet;
    }

    /// <summary>A hall under the meadow, its roof so many metres under the grass: her hole is 2.9 m deep (its ball has 7.66 m), and six metres have to stay over any hollow.</summary>
    [Theory]
    [InlineData(5, true), InlineData(8.5f, true), InlineData(9.5f, false), InlineData(20, false)]
    public void SheOpensNoWayIntoAHallFromAbove(float roof, bool spared)
    {
        var vaults = Land((x, y, z) => x is > 196 and < 204 && z is > 196 and < 204 && y < 100 - roof && y > 100 - roof - 4 ? (byte)0 : null);
        Assert.Equal(spared ? VaultSays.Hollow : VaultSays.Digs, Asked(vaults, 200, 200, 7.66f, HuntGround.DiveDeep));
        // Beside it, where the hole ends before the hall begins, she digs.
        Assert.Equal(VaultSays.Digs, Asked(vaults, 210, 200, 7.66f, HuntGround.DiveDeep));
    }

    /// <summary>Its own walls: twelve metres from the middle of a great hole, a metre and a half from the edge of a small one's ball. The widest of those is her fall's.</summary>
    [Theory]
    [InlineData(7.66f, 11, true), InlineData(7.66f, 13, false), InlineData(5.78f, 7, true), InlineData(5.78f, 8, false), InlineData(1.8f, 3, true), InlineData(1.8f, 4, false)]
    public void ItsWallsStayWholeAndStandingFree(float radius, float away, bool spared)
    {
        var vaults = Land((x, y, z) => x > 200 && x < 202 && y is > 95 and < 104 ? (byte)200 : null);
        Assert.Equal(spared ? VaultSays.Walls : VaultSays.Digs, Asked(vaults, 200 - away, 200, radius, Math.Min(radius, 2.9f)));
    }

    [Theory]
    [InlineData(5.3f, 5, true), InlineData(5.3f, 6, true), InlineData(5.3f, 8, false), InlineData(7.3f, 8, true)]
    public void VaultWallsAreSparedByTheWidthOfTheActualCut(float reach, float away, bool spared)
    {
        var vaults = Land((x, y, z) => x > 200 && x < 202 && y is > 95 and < 104 ? (byte)200 : null);
        HuntDig place = new(new(0, 99, 0), reach, false, Level: HuntGround.PlaceHalf);
        // The sphere that keeps villagers and protected zones clear is taller and wider than the cut.
        var says = VaultSays.NotYet;
        for (var i = 0; i < 60 && says == VaultSays.NotYet; i++)
        {
            says = vaults.Says(200 - away, 104.5, 200, 8, place);
            vaults.Step();
        }
        Assert.Equal(spared ? VaultSays.Walls : VaultSays.Digs, says);
    }

    [Theory, InlineData(4, true), InlineData(10, false)]
    public void APlaceByATombLeavesTheRoofOverAHall(float roof, bool spared)
    {
        var vaults = Land((x, y, z) => y < 100 - roof && y > 100 - roof - 4 ? (byte)0 : null);
        HuntDig place = new(new(0, 99, 0), 5.3f, false, Level: HuntGround.PlaceHalf);
        var says = VaultSays.NotYet;
        for (var i = 0; i < 60 && says == VaultSays.NotYet; i++)
        {
            says = vaults.Says(200, 104.5, 200, 8, place);
            vaults.Step();
        }
        Assert.Equal(spared ? VaultSays.Hollow : VaultSays.Digs, says);
    }

    [Fact]
    public void WhatTheGameHasNotLoadedIsAskedForAgainAndNeverTakenForSolid()
    {
        var there = false;
        var vaults = Land((_, _, _) => null, () => there);
        Assert.Equal(VaultSays.NotYet, Asked(vaults, 200, 200, 7.66f, 2.9f));
        there = true;
        Assert.Equal(VaultSays.Digs, Asked(vaults, 200, 200, 7.66f, 2.9f));
        // What is known isn't looked at again.
        Assert.Equal((VaultSays.Digs, 0), (vaults.Says(200, 100 - 2.9 + 7.66, 200, 7.66f), vaults.Waiting));
    }
}
