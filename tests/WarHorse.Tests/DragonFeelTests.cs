// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Her weight: what the server says of it (<see cref="DragonShow"/>), and what is seen and felt of it on each player's screen (<see cref="DragonFeels"/>).</summary>
public sealed class DragonFeelTests
{
    private static readonly EntityId She = new(500);
    private static readonly WorldPosition Feet = new(1000, 100, 2000);

    // ---------------------------------------------------------------------------------------------------------- the server

    internal sealed class Server : IDragonShowHost
    {
        internal readonly List<DragonFeltWord> Felt = [];
        internal readonly List<DragonStruckWord> Hits = [];
        internal int Jolted;
        internal readonly List<double> JoltedBy = [];
        internal readonly List<(EntityId On, DragonLandedWord Word)> Landed = [];
        internal readonly List<(EntityId Rider, double Metres)> Knocked = [];
        internal WorldPosition Body = Feet;
        internal Quaternion Turn = Quaternion.Identity;
        internal Func<double, double, double>? Land;
        public double? Ground(WorldPosition from, double down)
        {
            var y = Land?.Invoke(from.X, from.Z) ?? 100;
            return from.Y >= y && from.Y - down <= y ? y : null;
        }
        public (WorldPosition Feet, Quaternion Turn)? Where(EntityId body) => (Body, Turn);
        public float Size(EntityId body) => 1;
        public void Tell(DragonBreathWord word) { }
        public void Tell(DragonFeltWord word) => Felt.Add(word);
        public void Tell(DragonStruckWord word) => Hits.Add(word);
        public void Tell(DragonCloudWord word) { }
        public EffectsAmount Amount { get; set; } = EffectsAmount.Full;
        public void Jolts(WorldPosition at, in FeltShake shake, double hard)
        {
            Jolted++;
            JoltedBy.Add(shake.Metres * hard);
        }
        public void Tell(EntityId on, DragonLandedWord word) => Landed.Add((on, word));
        public void Jolts(EntityId rider, double metres) => Knocked.Add((rider, metres));
        public void Tell(DragonBurnsWord word) { }
    }

    [Fact]
    public void EveryBlowAndEveryFallOfHersIsSeenAndFelt()
    {
        // The breath and the ground it burns have a way of their own, what strikes the ground as she dies is said for itself, and as her rage ends her glow only goes out; of a blow in its sign one sees her body; and her storm, her dive and the red sky have courses of their own (DragonStormTests, DragonDiveTests, RedSkyTests). A tamed one's stroke is told to the grass alone, and where the ground cracks nothing has come yet.
        foreach (var what in Enum.GetValues<DragonDoes>().Except([DragonDoes.Breath, DragonDoes.GroundBurns, DragonDoes.Dies, DragonDoes.Cools, DragonDoes.Winds, DragonDoes.Cracks, DragonDoes.Storm, DragonDoes.Tops, DragonDoes.Bomb, DragonDoes.RedSky, DragonDoes.Douses]))
        {
            var felt = DragonFeel.Of(what, what == DragonDoes.Dazed ? DragonPhase.Sign : DragonPhase.Now);
            // What the net throws up as it falls and bursts belongs to the net's own clip (TrapMoves), and a shot, a chain that goes tight, or two that pull, are to be seen themselves (HarpoonPlay, HarpoonShow).
            Assert.True(felt is { Shakes.Length: > 0 } && (felt.Looks.Length > 0 || what is DragonDoes.NetFalls or DragonDoes.NetOnHer or DragonDoes.NetBursts or DragonDoes.Harpoon or DragonDoes.Chained or DragonDoes.TornDown), what.ToString());
            Assert.All(felt.Looks, l => Assert.Contains(l.Look, DragonKinds.Effects));
            Assert.All(felt.Shakes, s => Assert.True(s is { Metres: > 0 and <= ViewShakes.Most, Seconds: > 0 } && s.Far > s.Full));
        }
        Assert.NotNull(DragonFeel.Of(DragonDoes.Leap, DragonPhase.Over));
        Assert.All(Enum.GetValues<DragonDoes>().SelectMany(d => Enum.GetValues<DragonPhase>().SelectMany(p => DragonFeel.Of(d, p)?.Looks ?? [])),
            l => Assert.Contains(l.Look, DragonKinds.Effects));
    }

    [Theory]
    [InlineData((int)DragonDoes.Tops, (int)DragonPhase.Now)]
    [InlineData((int)DragonDoes.Tops, (int)DragonPhase.Over)]
    [InlineData((int)DragonDoes.Bomb, (int)DragonPhase.Sign)]
    [InlineData((int)DragonDoes.Bomb, (int)DragonPhase.Over)]
    [InlineData((int)DragonDoes.RedSky, (int)DragonPhase.Sign)]
    [InlineData((int)DragonDoes.RedSky, (int)DragonPhase.Over)]
    [InlineData((int)DragonDoes.Meteor, (int)DragonPhase.Sign)]
    [InlineData((int)DragonDoes.Spit, (int)DragonPhase.Sign)]
    public void TheScreenAcceptsTheServersSignsEvenFromTheTopOrTheFarSideOfHerRound(int what, int phase)
    {
        var away = (DragonDoes)what == DragonDoes.Spit ? HuntNumbers.TossesFar : 0;
        var host = new Server { Body = Feet with { X = Feet.X + away, Y = Feet.Y + (away > 0 ? HuntNumbers.SwingHigh : RageCourse.High) } };
        var way = (DragonDoes)what switch
        {
            DragonDoes.Meteor => -Vector3.UnitY * HuntFinale.Longest,
            DragonDoes.Spit => new(-away, -HuntNumbers.SwingHigh, 0),
            _ => Vector3.UnitZ,
        };
        new DragonShow(host).Does(new((DragonDoes)what, (DragonPhase)phase, She, Feet, way, what == (int)DragonDoes.RedSky ? HuntFinale.SkyReach : HuntNumbers.DiveWide, Seconds: 2));
        var writer = new NetWriter();
        Assert.Single(host.Felt).Encode(writer);
        var reader = new NetReader(writer.ToArray());
        var word = DragonFeltWord.Decode(ref reader);
        Assert.True(word.Sound, $"{word.What} {word.Phase}, feet {word.Feet}, flight {word.Far}");
        Assert.Equal(Feet, word.At);
        Assert.Equal(way.Length(), word.Far, 3);
        Assert.False((word with { Far = float.PositiveInfinity }).Sound);
        Assert.False((word with { Feet = new(float.NaN, 0, 0) }).Sound);
    }

    [Fact]
    public void TheEndOfABlowIsToldWhereItsSignMayHaveToBeCalledOff()
    {
        var host = new Server { Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2) };        // she looks to +X
        var show = new DragonShow(host);
        var at = Feet with { Z = Feet.Z + 6.5 };
        show.Does(new(DragonDoes.Swipe, DragonPhase.Sign, She, at, Vector3.UnitZ, 9, Seconds: 1.1f));
        show.Does(new(DragonDoes.Swipe, DragonPhase.Over, She, at, Vector3.UnitZ, 9));
        show.Does(new(DragonDoes.Kick, DragonPhase.Over, She, at, Vector3.UnitZ, 3));
        Assert.Equal([DragonPhase.Sign, DragonPhase.Over], host.Felt.Select(f => f.Phase));
        var sign = host.Felt[0];
        Assert.Equal(1.1f, sign.Seconds);
        Assert.Equal(MathF.PI / 2, sign.Nose, 3);
        Assert.Equal(new Vector3(0, 0, -6.5f), sign.Feet);
        Assert.Equal(0, host.Jolted);
        Assert.All(host.Felt, f => Assert.True(f.Sound));
    }

    // ------------------------------------------------------------------------------------------------------ her fight's looks

    private static DragonFeltWord Says(DragonDoes what, DragonPhase phase, Vector3 way = default, float seconds = 0) =>
        new(what, phase, She, Feet, way, 1, DragonNumbers.MadeAt) { Seconds = seconds };

    private static void Runs(DragonFeels feels, double from, double to)
    {
        for (var t = from; t <= to + 1e-9; t += 1 / 60.0) feels.Step(t);
    }

    [Fact]
    public void HerWindBlowsOutTheFiresSoFarRoundAndNoOthers()
    {
        var screen = new Screen();
        var feels = new DragonFeels(screen);
        foreach (var far in (double[])[5, 40])
            feels.Hear(Says(DragonDoes.Spit, DragonPhase.Now, Vector3.UnitX, 8) with { At = Feet with { X = Feet.X + far } });
        feels.Step(10);
        var flames = screen.Fight.Select((f, i) => (f.Look, f.At, Handle: new VfxHandle((uint)i + 1))).Where(f => f.Look == DragonKinds.Burns).ToList();
        Assert.Equal(2, flames.Count);
        feels.Hear(Says(DragonDoes.Douses, DragonPhase.Now) with { Reach = 27 });
        feels.Step(11);
        // The flames near her go and their light with them; those farther off burn on, and nothing else of the burst is touched.
        var near = flames.Single(f => f.At.X == Feet.X + 5);
        Assert.Equal([near.Handle], screen.Stopped);
        Assert.Equal([near.At], screen.Doused);
    }

    /// <summary>When an older trench bursts again its short fire uses the seven heights the server measured for its sides, keeping the same effect, size, duration and light.</summary>
    [Theory]
    [InlineData(EffectsAmount.Full, 1f)]
    [InlineData(EffectsAmount.Reduced, 0.67f)]
    public void FireInAnEruptingTrenchUsesTheSevenHeightsMeasuredForItsSides(EffectsAmount amount, float share)
    {
        var host = new Server
        {
            Amount = amount,
            Land = (x, _) => 100 + 0.35 * (x - Feet.X) - 1.1 * Math.Max(0, 1 - Math.Pow((x - Feet.X) / 2.5, 2)),
        };
        new DragonShow(host).Does(new(DragonDoes.Erupts, DragonPhase.Now, She, Feet, Vector3.UnitZ, HuntNumbers.SeamWide, Digs: true));
        var sent = Assert.Single(host.Felt);
        Assert.Equal(DragonFeltWord.Bearings, sent.Ground.Count);
        Assert.Contains(sent.Ground, h => h > 0.2f);
        Assert.Contains(sent.Ground, h => h < -0.2f);

        var writer = new NetWriter();
        sent.Encode(writer);
        var reader = new NetReader(writer.ToArray());
        var heard = DragonFeltWord.Decode(ref reader);
        Assert.True(heard.Sound);
        Assert.Equal(sent.Ground, heard.Ground);

        var screen = new Screen();
        var feels = new DragonFeels(screen);
        feels.Hear(heard);
        feels.Step(10);

        // The eruption curtain stays on Show; the short fire passes all seven heights to Lies.
        Assert.Contains(screen.Fight, f => f.Look == DragonKinds.Erupts);
        var laid = Assert.Single(screen.Laid);
        Assert.Equal(DragonKinds.RockBurns, laid.Look);
        Assert.Equal(heard.At, laid.At);
        Assert.Equal((float)(0.8 * DragonFeel.AsLarge), laid.Size, 4);
        Assert.Equal(4f, laid.Number0);
        Assert.Equal(DragonFeel.Lasts(DragonKinds.RockBurns, 4), laid.Lasts);
        Assert.Equal(share, laid.Share, 3);
        Assert.Equal(sent.Ground, laid.Ground);

        var lit = Assert.Single(screen.Lit);
        Assert.Equal(heard.At, lit.At);
        Assert.Equal(4.3, lit.Seconds, 3);
        Assert.Equal(8 * laid.Size, lit.Metres, 3);
        feels.Hear(Says(DragonDoes.Douses, DragonPhase.Now) with { At = heard.At, Reach = 10 });
        feels.Step(11);
        Assert.Single(screen.Stopped);
        Assert.Equal([heard.At], screen.Doused);

        // Without measured heights it falls back to Show with the same short fire.
        var flat = new Screen();
        var flatFeels = new DragonFeels(flat);
        flatFeels.Hear(heard with { Ground = [] });
        flatFeels.Step(10);
        Assert.Empty(flat.Laid);
        Assert.Contains(flat.Fight, f => f.Look == DragonKinds.RockBurns);
    }

    [Theory]
    [InlineData(-1, 1), InlineData(1, 0)]
    public void AWingsSignGathersAtThatShoulderAndItsSwingRunsTheRightWayRound(int side, float round)
    {
        var screen = new Screen();
        var feels = new DragonFeels(screen);
        feels.Hear(Says(DragonDoes.Swipe, DragonPhase.Sign, side * Vector3.UnitX, 1.1f));
        feels.Step(10);
        var gathers = Assert.Single(screen.Fight);
        Assert.Equal((DragonKinds.Gathers, 1.1f), (gathers.Look, gathers.Number0));
        Assert.Equal(Feet.X + 2.2 * side, gathers.At.X, 3);
        Assert.Equal(Feet.Z + 2.5, gathers.At.Z, 3);
        Assert.Equal(0.7f, screen.Shown[0].Size, 3);
        feels.Hear(Says(DragonDoes.Swipe, DragonPhase.Now, side * Vector3.UnitX, 0.6f));
        feels.Hear(Says(DragonDoes.Swipe, DragonPhase.Over, side * Vector3.UnitX));
        Runs(feels, 11.1, 11.15);
        var swing = screen.Fight[^1];
        Assert.Equal((DragonKinds.Swipe, 0.42f, round), (swing.Look, swing.Number0, swing.Number7));
        // The blow came: nothing is called off.
        Assert.Empty(screen.CalledOff);
    }

    /// <summary>The game ends an effect after the seconds in its file, 1.0 to 1.6 for these, whatever their number0 says: so it has to be told for each of them.</summary>
    [Fact]
    public void WhateverSheShowsForSecondsOfOursTheGameKeepsThatLong()
    {
        var timed = 0;
        foreach (var what in Enum.GetValues<DragonDoes>())
            foreach (var phase in Enum.GetValues<DragonPhase>())
            {
                if (DragonFeel.Of(what, phase) is not { } felt || !felt.Looks.Any(l => l.Real)) continue;
                var screen = new Screen();
                var feels = new DragonFeels(screen);
                // In her rage, so that all of it is seen; and longer than any file says.
                feels.Hear(Says(DragonDoes.Enrages, DragonPhase.Now));
                feels.Hear(new DragonFeltWord(what, phase, She, Feet, Vector3.UnitX, 1, DragonNumbers.MadeAt) { Seconds = 7, Far = 10, Reach = what == DragonDoes.Storm ? 19 : 0 });
                Runs(feels, 10, 13);
                Assert.NotEmpty(screen.Fight);
                foreach (var shown in screen.Fight)
                {
                    if (shown.Look == DragonKinds.Gob) Assert.Equal(IFeltScreen.UntilStops, shown.Lasts);
                    // One that is told its seconds, and one that has eight of its own.
                    var seconds = !float.IsNaN(shown.Number0) ? shown.Number0 : shown.Look is DragonKinds.Smoulders or DragonKinds.Burns ? 8 : (double?)null;
                    if (seconds is null) continue;
                    timed++;
                    Assert.True(shown.Lasts >= seconds + 0.999, $"{what} {phase} {shown.Look}: {shown.Lasts} for {seconds}");
                }
            }
        Assert.True(timed >= 9, $"{timed}");
        Assert.Equal(12, DragonFeel.Lasts(DragonKinds.Burns, 8)!.Value, 6);
        Assert.Equal(12, DragonFeel.Lasts(DragonKinds.Smoulders, double.NaN)!.Value, 6);
        Assert.Equal(8.8, DragonFeel.Lasts(DragonKinds.Cracks, 2.8)!.Value, 6);
        Assert.Equal(4, DragonFeel.Lasts(DragonKinds.Ring, double.NaN)!.Value, 6);
        // What has its seconds in its file is left to it.
        Assert.Null(DragonFeel.Lasts(DragonKinds.Crater5, double.NaN));
    }

    /// <summary>A game of before there was a word for the stroke of a tamed one gets it as a number it doesn't know, as this one gets the next that is made.</summary>
    [Fact]
    public void AWordThatIsNewerThanThisGameIsNothingAndSpoilsNothing()
    {
        var newer = (DragonDoes)(Enum.GetValues<DragonDoes>().Max(static d => (int)d) + 1);
        var w = new NetWriter();
        Says(newer, DragonPhase.Now).Encode(w);
        var reader = new NetReader(w.ToArray());
        var heard = DragonFeltWord.Decode(ref reader);
        Assert.Equal((newer, true), (heard.What, heard.Sound));

        var screen = new Screen();
        var feels = new DragonFeels(screen);
        feels.Hear(Says(DragonDoes.Swipe, DragonPhase.Sign, -Vector3.UnitX, 1.1f));
        feels.Step(10);
        var (shown, shaken) = (screen.Shown.Count, screen.Shaken.Count);
        foreach (var phase in Enum.GetValues<DragonPhase>()) feels.Hear(heard with { Phase = phase });
        feels.Hear(Says(DragonDoes.Winds, DragonPhase.Now));
        feels.Step(10.02);
        Assert.Equal((shown, shaken), (screen.Shown.Count, screen.Shaken.Count));
        Assert.Empty(screen.CalledOff);
    }

    [Fact]
    public void ABlowThatDoesNotComeTakesItsSignWithIt()
    {
        var screen = new Screen();
        var feels = new DragonFeels(screen);
        feels.Hear(Says(DragonDoes.Swipe, DragonPhase.Sign, -Vector3.UnitX, 1.1f));
        feels.Hear(Says(DragonDoes.Lash, DragonPhase.Sign, -Vector3.UnitX, 1.2f));
        feels.Step(10);
        feels.Hear(Says(DragonDoes.Swipe, DragonPhase.Over, -Vector3.UnitX));
        feels.Hear(Says(DragonDoes.Lash, DragonPhase.Over, -Vector3.UnitX));
        Runs(feels, 10.1, 12);
        // The wing's dust was there and goes; the tail's scraping never begins.
        Assert.Equal([DragonKinds.Gathers], screen.Fight.Select(f => f.Look));
        Assert.Equal(new VfxHandle(1), Assert.Single(screen.CalledOff));
        Assert.False(feels.Any);
    }

    [Theory]
    [InlineData(-1, 1.2f, true), InlineData(1, 1.2f, true), InlineData(-1, 0.8f, false)]
    public void TheTailsLooksFollowItOutAndBack(int goes, float until, bool drawn)
    {
        var screen = new Screen();
        var feels = new DragonFeels(screen);
        var rightward = goes > 0 ? 1f : 0;
        feels.Hear(Says(DragonDoes.Lash, DragonPhase.Sign, goes * Vector3.UnitX, until));
        Runs(feels, 10, 10 + until);
        feels.Hear(Says(DragonDoes.Lash, DragonPhase.Now, goes * Vector3.UnitX, 1));
        Runs(feels, 10 + until, 11 + until);
        string[] looks = [.. drawn ? new[] { DragonKinds.Scrapes } : [], DragonKinds.Lash, DragonKinds.Steps, DragonKinds.Thuds, DragonKinds.Scrapes];
        Assert.Equal(looks, screen.Fight.Select(f => f.Look));
        if (drawn)
        {
            // Drawn out to the side it does not go to, until the whip.
            Assert.Equal(until - 0.4, screen.Fight[0].Number0, 3);
            Assert.Equal(1 - rightward, screen.Fight[0].Number7);
        }
        var (lash, thuds, home) = (screen.Fight[^4], screen.Fight[^2], screen.Fight[^1]);
        Assert.Equal((0.5f, rightward), (lash.Number0, lash.Number7));
        // It starts a hundred degrees off her nose, on the side it was drawn to.
        var ahead = Vector3.Transform(Vector3.UnitZ, lash.Turn);
        Assert.Equal(-goes * 0.985, ahead.X, 2);
        Assert.Equal(-0.174, ahead.Z, 2);
        Assert.Equal(Feet.X + goes * 6.475, thuds.At.X, 2);
        Assert.True(float.IsNaN(thuds.Number7));
        Assert.Equal((1.1f, 1 - rightward), (home.Number0, home.Number7));
    }

    [Fact]
    public void BothWingsOfTheGustLieOnTheGroundAndAreDraggedHome()
    {
        var screen = new Screen();
        var feels = new DragonFeels(screen);
        feels.Hear(Says(DragonDoes.Gust, DragonPhase.Now, Vector3.UnitZ, 0.3f));
        Runs(feels, 10, 10.35);
        Assert.Empty(screen.Fight);
        Runs(feels, 10.35, 11);
        Assert.Equal([DragonKinds.GustThuds, DragonKinds.GustThuds, DragonKinds.Scrapes, DragonKinds.Scrapes], screen.Fight.Select(f => f.Look));
        foreach (var (side, thuds, home) in new[] { (-1, screen.Fight[0], screen.Fight[2]), (1, screen.Fight[1], screen.Fight[3]) })
        {
            // Ten metres out along the wing, 58 degrees off her nose, and it lies the way the wing does.
            Assert.Equal((Feet.X + side * 8.48, Feet.Z + 5.3), (thuds.At.X, thuds.At.Z), (a, b) => Math.Abs(a.Item1 - b.Item1) < 0.02 && Math.Abs(a.Item2 - b.Item2) < 0.02);
            Assert.Equal(side * 0.848, Vector3.Transform(Vector3.UnitZ, thuds.Turn).X, 2);
            // Dragged round behind her: her left wing against the clock seen from above, her right one with it.
            Assert.Equal((0.4f, side < 0 ? 1f : 0), (home.Number0, home.Number7));
            Assert.Equal((Feet.X, Feet.Z), (home.At.X, home.At.Z));
            Assert.Equal(side * 0.866, Vector3.Transform(Vector3.UnitZ, home.Turn).X, 2);
        }
    }

    /// <summary>Her left side of the net goes all at once, with an effect of its own; on her right single ropes snap.</summary>
    [Theory]
    [InlineData(0.4f, 0), InlineData(0.7f, 1)]
    public void OnlyTheRopesOnHerRightThrowUpFibres(float torn, int many)
    {
        var screen = new Screen();
        var feels = new DragonFeels(screen);
        feels.Hear(new DragonFeltWord(DragonDoes.NetTears, DragonPhase.Now, She, Feet, Vector3.UnitX, torn, DragonNumbers.MadeAt));
        Runs(feels, 10, 11);
        Assert.Equal(many, screen.Shown.Count(s => s.Look == DragonKinds.Ropes));
        Assert.NotEmpty(screen.Shaken);
    }

    [Fact]
    public void TheGobFliesFromHerMouthToWhereItComesDownInItsTime()
    {
        var screen = new Screen { Sees = JawsSeen.Unknown };
        var feels = new DragonFeels(screen);
        var way = new Vector3(0, -4, 20);
        feels.Hear(new DragonFeltWord(DragonDoes.Spit, DragonPhase.Sign, She, Feet with { Z = Feet.Z + 20 }, Vector3.Normalize(way), 1, DragonNumbers.MadeAt) { Seconds = 1.5f, Far = way.Length() });
        feels.Step(10);
        Assert.Equal([(DragonKinds.Embers, 2.5), (DragonKinds.Gob, IFeltScreen.UntilStops)], screen.Fight.Select(f => (f.Look, f.Lasts!.Value)));
        Assert.Equal(1.5f, screen.Fight[0].Number0);
        Assert.Equal(104, screen.Fight[1].At.Y, 3);
        feels.Step(10.75);
        var half = screen.Moved[^1].At;
        // Halfway it is well over the straight line from her mouth to the ground.
        Assert.Equal(Feet.Z + 10, half.Z, 3);
        Assert.Equal(106, half.Y, 2);
        Assert.Empty(screen.Stopped);
        feels.Step(11.5);
        Assert.Equal(new VfxHandle(2), Assert.Single(screen.Stopped));
        Assert.False(feels.Any);
    }

    /// <summary>It leaves her jaws where this screen draws them, the way they point, and comes down where and when it was told and as steeply as from anywhere.</summary>
    [Fact]
    public void TheGobLeavesHerJawsAsTheyPoint()
    {
        foreach (var way in (Vector3[])[Vector3.UnitY, Vector3.Normalize(new(0, 0.45f, 0.89f)), Vector3.Normalize(new(0.1f, -0.8f, 0.6f))])
        {
            var screen = new Screen { Points = way, Mouth = Feet with { X = Feet.X + 0.4, Y = 105.8, Z = Feet.Z - 1 } };
            var feels = new DragonFeels(screen);
            // The server's word is a little beside it: she has moved on meanwhile.
            var to = Feet with { Z = Feet.Z + 20 };
            var told = new Vector3(0, -5.5f, 20);
            feels.Hear(new DragonFeltWord(DragonDoes.Spit, DragonPhase.Sign, She, to, Vector3.Normalize(told), 1, DragonNumbers.MadeAt) { Seconds = 2, Far = told.Length() });
            feels.Step(10);
            Assert.Equal(screen.Mouth, screen.Fight[1].At);
            // With a flash there, and nothing bursts out of the ground.
            Assert.Equal(screen.Mouth, Assert.Single(screen.Shown, s => s.Look == DragonKinds.GobLeaves).At);
            Assert.DoesNotContain(screen.Shown, s => s.Look == DragonKinds.GobErupts);
            for (var t = 1; t < 200; t++) feels.Step(10 + t / 100.0);
            var course = screen.Moved.Skip(1).Select(m => new Vector3((float)(m.At.X - screen.Mouth.X), (float)(m.At.Y - screen.Mouth.Y), (float)(m.At.Z - screen.Mouth.Z))).ToList();
            Assert.InRange(Vector3.Dot(Vector3.Normalize(course[0]), way), 0.995f, 1.001f);
            Assert.All(course.Zip(course.Skip(1)), pair => Assert.True((pair.Second - pair.First).Length() < 0.5f, $"{way}: it jumps from {pair.First} to {pair.Second}"));
            var end = new Vector3((float)(to.X - screen.Mouth.X), (float)(to.Y - screen.Mouth.Y), (float)(to.Z - screen.Mouth.Z));
            Assert.True((course[^1] - end).Length() < 0.3f, $"{way}: {course[^1]} for {end}");
            Assert.True(Vector3.Normalize(course[^1] - course[^2]).Y < -0.6f, $"{way}: it comes in flat");
            Assert.Empty(screen.Stopped);
            feels.Step(12);
            Assert.Single(screen.Stopped);
        }
    }

    /// <summary>High over where it comes down she is on her way up, 20 m/s fast: thrown ahead out of her jaws it would come back through her throat. It goes on with her for a moment and is shaken off under her, past her breast; and it comes down where and when it was told.</summary>
    [Theory]
    [InlineData(25)]
    [InlineData(45)]
    [InlineData(65)]
    public void AsSheClimbsItIsShakenOffUnderHer(double nose)
    {
        Vector3 way = new(0, (float)Math.Sin(nose * Math.PI / 180), (float)Math.Cos(nose * Math.PI / 180)), under = new(0, -way.Z, way.Y);
        foreach (var far in (float[])[-30, -8, 4, 20, 40])
        {
            // This screen draws her some metres behind where the server has her by now.
            var screen = new Screen { Points = way, Mouth = Feet with { Y = 160 } };
            var feels = new DragonFeels(screen);
            var to = Feet with { Z = Feet.Z + far };
            var told = new Vector3(0, -65, far - 5);
            feels.Hear(new DragonFeltWord(DragonDoes.Spit, DragonPhase.Sign, She, to, Vector3.Normalize(told), 1, DragonNumbers.MadeAt) { Seconds = 2, Far = told.Length() });
            feels.Step(10);
            Assert.Equal(screen.Mouth, screen.Fight[1].At);
            for (var t = 1; t < 200; t++) feels.Step(10 + t / 100.0);
            var course = screen.Moved.Skip(1).Select(m => new Vector3((float)(m.At.X - screen.Mouth.X), (float)(m.At.Y - screen.Mouth.Y), (float)(m.At.Z - screen.Mouth.Z))).ToList();
            // As she sees it while she flies on: how far it has fallen back along her, and how far under her it is by then.
            for (var i = 0; i < 90; i++)
            {
                var off = course[i] - way * (20 * (i + 1) / 100f);
                var (back, down) = (-Vector3.Dot(off, way), Vector3.Dot(off, under));
                if (back is > 1.5f and < 9) Assert.True(down > 1.6f, $"{nose} degrees up, {far} m ahead: {back:0.0} m back it is only {down:0.0} m under her jaws");
            }
            var end = new Vector3((float)(to.X - screen.Mouth.X), (float)(to.Y - screen.Mouth.Y), (float)(to.Z - screen.Mouth.Z));
            Assert.True((course[^1] - end).Length() < 1, $"{nose} {far}: {course[^1]} for {end}");
            feels.Step(12);
            Assert.Single(screen.Stopped);
        }
    }

    /// <summary>Whoever is too far to have her drawn, or hasn't yet, sees it leave from where she is all the same; and what the ground throws far from her still bursts out of it.</summary>
    [Theory]
    [InlineData(6, DragonKinds.GobLeaves)]
    [InlineData(13, DragonKinds.GobLeaves)]
    [InlineData(25, DragonKinds.GobErupts)]
    public void WhereSheIsNotDrawnTheGobStillLeavesHer(double away, string look)
    {
        var screen = new Screen { Sees = JawsSeen.Unknown, Mouth = default };
        var feels = new DragonFeels(screen);
        var to = Feet with { Z = Feet.Z + 40 };
        // She stands so far behind the place where it starts.
        feels.Hear(new DragonFeltWord(DragonDoes.Spit, DragonPhase.Sign, She, to, Vector3.UnitZ, 1, DragonNumbers.MadeAt) { Seconds = 1.5f, Far = 40, Feet = new(0, 0, (float)(-40 - away)) });
        feels.Step(10);
        Assert.Equal(Feet, Assert.Single(screen.Shown, s => s.Look == look).At);
        Assert.Single(screen.Shown, s => s.Look is DragonKinds.GobLeaves or DragonKinds.GobErupts);
    }

    /// <summary>What comes out of the fire on the ground isn't hers, wherever she is by then.</summary>
    [Fact]
    public void WhatTheFireOnTheGroundThrowsDoesNotComeOutOfHerJaws()
    {
        var screen = new Screen { Points = Vector3.UnitY, Mouth = Feet with { Y = 118, Z = Feet.Z + 30 } };
        var feels = new DragonFeels(screen);
        feels.Hear(new DragonFeltWord(DragonDoes.Spit, DragonPhase.Sign, She, Feet with { Z = Feet.Z + 20 }, Vector3.UnitZ, 1, DragonNumbers.MadeAt) { Seconds = 1.5f, Far = 20 });
        feels.Step(10);
        Assert.Equal(Feet, screen.Fight[1].At);
        // It bursts out of the ground there, and nothing flashes at her jaws.
        Assert.Equal(Feet, Assert.Single(screen.Shown, s => s.Look == DragonKinds.GobErupts).At);
        Assert.DoesNotContain(screen.Shown, s => s.Look == DragonKinds.GobLeaves);
        feels.Step(10.75);
        Assert.Equal(Feet.Z + 10, screen.Moved[^1].At.Z, 3);
    }

    /// <summary>The first question about a body is answered a step later: the gob waits for that, and bursts no later. If no answer comes it leaves from where the server says.</summary>
    [Fact]
    public void TheGobWaitsAStepToSeeHerJaws()
    {
        foreach (var answers in (bool[])[true, false])
        {
            var screen = new Screen { Sees = JawsSeen.NotYet, Mouth = Feet with { Y = 105 } };
            var feels = new DragonFeels(screen);
            var told = new Vector3(0, -4, 20);
            feels.Hear(new DragonFeltWord(DragonDoes.Spit, DragonPhase.Sign, She, Feet with { Z = Feet.Z + 20 }, Vector3.Normalize(told), 1, DragonNumbers.MadeAt) { Seconds = 1.5f, Far = told.Length() });
            feels.Step(10);
            Assert.DoesNotContain(screen.Fight, f => f.Look == DragonKinds.Gob);
            if (answers) screen.Sees = JawsSeen.Drawn;
            feels.Step(10.02);
            feels.Step(10.12);
            Assert.Equal(answers ? 105 : 104, screen.Fight.Single(f => f.Look == DragonKinds.Gob).At.Y, 3);
            feels.Step(11.49);
            Assert.Empty(screen.Stopped);
            feels.Step(11.501);
            Assert.Single(screen.Stopped);
        }
    }

    [Fact]
    public void InHerRageSheGlowsAndTheGroundCracksUnderHerFeet()
    {
        var screen = new Screen();
        var feels = new DragonFeels(screen);
        feels.Hear(Says(DragonDoes.Kick, DragonPhase.Now));
        feels.Hear(Says(DragonDoes.Enrages, DragonPhase.Now) with { Hard = 0.5f });
        feels.Step(10);
        Assert.Equal([DragonKinds.Crater3], screen.Fight.Select(f => f.Look));
        Assert.Empty(screen.Worn);
        feels.Hear(Says(DragonDoes.Enrages, DragonPhase.Now));
        feels.Hear(Says(DragonDoes.Steps, DragonPhase.Now));
        feels.Hear(Says(DragonDoes.Kick, DragonPhase.Now));
        feels.Step(10.9);
        // The ground knows it at once, and her own fire comes with her next roar.
        Assert.Empty(screen.Worn);
        feels.Hear(Says(DragonDoes.Roars, DragonPhase.Now));
        feels.Step(11);
        Assert.Equal([DragonKinds.Crater3, DragonKinds.StepsRage, DragonKinds.Crater3, DragonKinds.Smoulders], screen.Fight.Select(f => f.Look));
        Assert.Equal(7, screen.Worn.Count);
        // Said again it is worn anew, not twice over.
        feels.Hear(Says(DragonDoes.Enrages, DragonPhase.Now));
        feels.Step(12);
        Assert.Equal((14, 7), (screen.Worn.Count, screen.Stopped.Count));
        feels.Hear(Says(DragonDoes.Dazed, DragonPhase.Sign));
        feels.Step(13);
        Assert.Equal(14, screen.Stopped.Count);
        // One that hasn't roared yet when it is over never glowed, whatever she roars about then.
        feels.Hear(Says(DragonDoes.Enrages, DragonPhase.Now));
        feels.Hear(Says(DragonDoes.Cools, DragonPhase.Now));
        feels.Hear(Says(DragonDoes.Roars, DragonPhase.Now));
        feels.Step(13.1);
        feels.Step(13.1 + DragonGlow.RoarsWithin);
        Assert.Equal((14, 14), (screen.Worn.Count, screen.Stopped.Count));
        // Killed in her rage, or flying off: the server says so, and the glow goes out. If she never roars it has come without that.
        foreach (var (ends, n) in ((DragonDoes, int)[])[(DragonDoes.Dies, 1), (DragonDoes.Cools, 2)])
        {
            var host = new Server();
            new DragonShow(host).Does(new(ends, DragonPhase.Now, She, Feet));
            feels.Hear(Says(DragonDoes.Enrages, DragonPhase.Now));
            feels.Step(14 + 20 * n);
            Assert.Equal(7 + 7 * n, screen.Worn.Count);
            feels.Step(14 + 20 * n + DragonGlow.RoarsWithin);
            feels.Hear(Assert.Single(host.Felt));
            feels.Step(15 + 20 * n + DragonGlow.RoarsWithin);
            Assert.Equal((14 + 7 * n, 14 + 7 * n), (screen.Worn.Count, screen.Stopped.Count));
        }
    }

    [Fact]
    public void ALeapBlowsAwayDustWhereSheWasAndStrikesWhereSheComesDown()
    {
        var host = new Server();
        var show = new DragonShow(host);
        var there = Feet with { X = 1020 };
        show.Does(new(DragonDoes.Leap, DragonPhase.Sign, She, there, Vector3.UnitX, 9, 1, 1));
        Assert.Empty(host.Felt);
        show.Does(new(DragonDoes.Leap, DragonPhase.Now, She, there, Vector3.UnitX, 9, 1, 1.65f));
        show.Does(new(DragonDoes.Leap, DragonPhase.Over, She, there, Vector3.UnitX, 9));
        Assert.Equal([Feet, there], host.Felt.Select(f => f.At));
        Assert.Equal(2, host.Jolted);
    }

    [Theory]
    [InlineData(0, 1), InlineData(10, 0.65), InlineData(19, 0.2)]
    public void TheWindOfHerWingsReachesTheGroundOnlyFromNear(double up, double hard)
    {
        var host = new Server { Body = Feet with { Y = 100 + up } };
        new DragonShow(host).Does(new(DragonDoes.Beats, DragonPhase.Now, She, host.Body));
        var said = Assert.Single(host.Felt);
        Assert.Equal(Feet, said.At);
        Assert.Equal(hard, said.Hard, 3);
    }

    [Fact]
    public void HighUpNothingOfABeatIsSaid()
    {
        var host = new Server { Body = Feet with { Y = 160 } };
        new DragonShow(host).Does(new(DragonDoes.Beats, DragonPhase.Now, She, host.Body));
        Assert.Empty(host.Felt);
    }

    [Fact]
    public void SplintersFlyAwayFromHerHoweverSheStands()
    {
        var host = new Server { Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2) };        // she looks to +X
        var show = new DragonShow(host);
        show.Struck(new(She, new(1002, 102.6, 1998), new(7), DragonLimb.Breast, DragonWeapon.Shot, 0.01f, true));
        show.Struck(new(She, new(1002, 102.6, 1998), new(7), DragonLimb.Breast, DragonWeapon.Blade, 0, false));
        Assert.True(host.Hits[0].Away is { Z: < -0.8f, Y: > 0.1f } away && Math.Abs(away.Length() - 1) < 1e-4);
        Assert.Equal((1f, true), (host.Hits[0].Size, host.Hits[0].Counts));
        Assert.False(host.Hits[1].Counts);
        Assert.All(host.Hits, h => Assert.True(h.Sound));
    }

    [Fact]
    public void AHarderHitIsLargerAndNoneIsNothing()
    {
        var sizes = new[] { 0, 0.001, 0.01, 0.05, 1 }.Select(s => DragonFeel.HitSize(s, DragonWeapon.Spell)).ToArray();
        Assert.Equal(sizes.Order(), sizes);
        Assert.True(sizes[0] >= 0.5 && sizes[^1] <= 1.61);
        Assert.True(DragonFeel.HitSize(0.01, DragonWeapon.Lingers) < sizes[2]);
    }

    // ---------------------------------------------------------------------------------------------------------- whom a blow strikes

    [Fact]
    public void TheBlowsOfTheSecondFightAreTheHeavyOnesAndTheBombTheHeaviest()
    {
        double Metres(DragonDoes what) => DragonFeel.Of(what, DragonFeel.Strikes(what))!.Shakes.Max(s => s.Metres);
        Assert.All(new[] { DragonDoes.Swipe, DragonDoes.Lash, DragonDoes.Slam }, what => Assert.True(Metres(what) > 0.3, what.ToString()));
        Assert.All(Enum.GetValues<DragonDoes>().Where(d => d is not (DragonDoes.Breath or DragonDoes.GroundBurns or DragonDoes.Dies or DragonDoes.Cools or DragonDoes.Dazed or DragonDoes.Bomb or DragonDoes.Storm or DragonDoes.Winds or DragonDoes.Cracks or DragonDoes.Tops or DragonDoes.RedSky or DragonDoes.Douses)),
            what => Assert.True(InAll(what) < InAll(DragonDoes.Bomb), what.ToString()));
        // Hers comes with the wall of dust: not the hardest for a blink, but the longest, and it goes on when the others have died away. The lens opens with it too (DiveShow).
        double InAll(DragonDoes what) => DragonFeel.Of(what, DragonFeel.Strikes(what))!.Shakes.Max(s => s.Metres * s.Seconds * s.Share(DiveShow.Near));
        // What she does with her weight and her voice is no blow: everybody feels all of it.
        Assert.False(DragonFeel.IsBlow(DragonDoes.Roars, DragonPhase.Now) || DragonFeel.IsBlow(DragonDoes.Steps, DragonPhase.Now) || DragonFeel.IsBlow(DragonDoes.Leap, DragonPhase.Now));
        Assert.True(DragonFeel.IsBlow(DragonDoes.Leap, DragonPhase.Over) && DragonFeel.IsBlow(DragonDoes.Swipe, DragonPhase.Now));
    }

    [Theory]
    [InlineData(false), InlineData(true)]
    public void WhoeverABlowStrikesFeelsAllOfItAndWhoStandsByHalf(bool wordFirst)
    {
        double Hardest(bool struck)
        {
            var screen = new Screen();
            var feels = new DragonFeels(screen);
            var moment = new DragonFeltWord(DragonDoes.Swipe, DragonPhase.Now, She, Feet, Vector3.UnitX, 1);
            var mine = new DragonLandedWord(She, DragonDoes.Swipe, Vector3.UnitX, 0.45f, true);
            // The two come in one step of the server; the screen may read them a step apart, either way round.
            if (struck && wordFirst) feels.Hear(mine);
            else feels.Hear(moment);
            feels.Step(1);
            if (struck)
            {
                if (wordFirst) feels.Hear(moment);
                else feels.Hear(mine);
                feels.Step(1);
            }
            return screen.Hardest;
        }
        Assert.Equal(Hardest(true) * DragonFeel.Bystander, Hardest(false), 3);
    }

    [Fact]
    public void WhoeverIsStruckIsKnockedTheWayTheBlowGoes()
    {
        Screen Struck(float share, bool thrown, FlightFeel wanted = FlightFeel.Full)
        {
            var screen = new Screen { Wanted = wanted };
            var feels = new DragonFeels(screen);
            feels.Hear(new DragonLandedWord(She, DragonDoes.Swipe, Vector3.UnitZ, share, thrown));
            for (var t = 0; t < 180; t++) feels.Step(10 + t / 60.0);
            // Without its moment too; and afterwards the view is the player's own again.
            Assert.False(feels.Any);
            return screen;
        }
        var hard = Assert.Single(Struck(0.45f, true).Knocks);
        Assert.Equal((Vector3.UnitZ, true), (hard.Way, hard.Thrown));
        Assert.True(hard.Metres > Assert.Single(Struck(0.45f, false).Knocks).Metres && hard.Metres <= ViewShakes.Most);
        Assert.True(Assert.Single(Struck(0.05f, false).Knocks).Metres < 0.06);
        Assert.Equal(0.35, Assert.Single(Struck(0.45f, true, FlightFeel.Calm).Knocks).Metres / hard.Metres, 3);
        Assert.Empty(Struck(0.45f, true, FlightFeel.Off).Knocks);
    }

    [Fact]
    public void TheServerTellsOnlyWhomItStrikes()
    {
        var host = new Server();
        var show = new DragonShow(host);
        show.Does(new(DragonDoes.Swipe, DragonPhase.Now, She, Feet, Vector3.UnitX));
        show.Landed(new(She, new(7), DragonDoes.Swipe, new Vector3(3, 0, 4), 1.4f, true));
        var (on, word) = Assert.Single(host.Landed);
        Assert.Equal((new EntityId(7), new Vector3(0.6f, 0, 0.8f), 1f), (on, word.Way, word.Share));
        Assert.True(word.Sound);
        // A rider who stands by gets half of the blow in the saddle, the one it strikes all of it.
        var (rider, metres) = Assert.Single(host.Knocked);
        Assert.Equal(new EntityId(7), rider);
        Assert.True(metres >= 2 * host.JoltedBy.Max() - 0.001);
        show.Landed(new(She, EntityId.None, DragonDoes.Swipe, default, 0.4f, false));
        Assert.Single(host.Landed);

        var w = new NetWriter();
        word.Encode(w);
        var reader = new NetReader(w.ToArray());
        Assert.Equal(word, DragonLandedWord.Decode(ref reader));
        Assert.False((word with { Share = float.NaN }).Sound || (word with { What = (DragonDoes)250 }).Sound || (word with { Way = new(9, 0, 0) }).Sound);
    }

    [Fact]
    public void HerStepsTrembleOnlyNearAndFeetThatFallTogetherAreFeltOnce()
    {
        (Screen Screen, double Hardest) Steps(double away, int feet)
        {
            var screen = new Screen { Me = Feet with { Z = Feet.Z + away } };
            var feels = new DragonFeels(screen);
            for (var i = 0; i < feet; i++) feels.Hear(new DragonFeltWord(DragonDoes.Steps, DragonPhase.Now, She, Feet with { X = Feet.X + 5 * i }, default, 1));
            feels.Step(1);
            return (screen, screen.Hardest);
        }
        var (one, two) = (Steps(3, 1), Steps(3, 2));
        Assert.InRange(one.Hardest, 0.02, 0.045);
        Assert.Equal(one.Hardest, two.Hardest, 3);
        // Each foot throws up its own dust.
        Assert.Equal(2, two.Screen.Shown.Count);
        Assert.Equal(0, Steps(30, 1).Hardest);
    }

    /// <summary>Where her fire glows out of her own skin nothing lies on her that looks like it; and nobody goes without either.</summary>
    [Fact]
    public void SeamsLieOnHerOnlyWhereSheDoesntGlowByHerself()
    {
        (Screen Screen, DragonFeels Feels) Rages(params (double Until, RageSeen Seen)[] sees)
        {
            var screen = new Screen();
            var feels = new DragonFeels(screen);
            foreach (var what in (DragonDoes[])[DragonDoes.Enrages, DragonDoes.Roars]) feels.Hear(new DragonFeltWord(what, DragonPhase.Now, She, Feet, Vector3.UnitZ, 1));
            var t = 0.0;
            foreach (var (until, seen) in sees)
                for (screen.Rages = seen; t < until; t += 0.05) feels.Step(10 + t);
            return (screen, feels);
        }
        const string Lies = DragonKinds.Rages, Within = DragonKinds.RagesWithin;
        static string[] Seven(string look) => [.. Enumerable.Repeat(look, 7)];
        // Not here: at once as before.
        Assert.Equal(Seven(Lies), Rages((0.05, RageSeen.Never)).Screen.WornLooks);
        // Her other look comes, and is there.
        Assert.Empty(Rages((0.5, RageSeen.NotYet), (3, RageSeen.Comes)).Screen.WornLooks);
        var (there, feels) = Rages((0.5, RageSeen.NotYet), (1.5, RageSeen.Comes), (8, RageSeen.There));
        Assert.Equal(Seven(Within), there.WornLooks);
        Assert.Empty(there.Stopped);
        feels.Hear(new DragonFeltWord(DragonDoes.Dazed, DragonPhase.Sign, She, Feet, Vector3.UnitZ, 1));
        feels.Step(20);
        Assert.Equal(7, there.Stopped.Count);
        // The server never says so: the seams, and they stay.
        Assert.Equal(Seven(Lies), Rages((30, RageSeen.NotYet)).Screen.WornLooks);
        // It takes long: the seams until it is there, never both.
        var late = Rages((0.5, RageSeen.NotYet), (6, RageSeen.Comes), (9, RageSeen.There)).Screen;
        Assert.Equal([.. Seven(Lies), .. Seven(Within)], late.WornLooks);
        Assert.Equal(7, late.Stopped.Count);
    }

    // ---------------------------------------------------------------------------------------------------------- the words

    [Fact]
    public void TheWordsArriveAsTheyWereSaid()
    {
        var felt = new DragonFeltWord(DragonDoes.Tail, DragonPhase.Now, She, Feet, Vector3.UnitX, 0.5f, 0.75f) { Seconds = 1.5f, Nose = -2, Feet = new(1, -2, 3), Far = 20 };
        var struck = new DragonStruckWord(Feet, Vector3.UnitY, 1.2f, false);
        var w = new NetWriter();
        felt.Encode(w);
        struck.Encode(w);
        var reader = new NetReader(w.ToArray());
        Assert.Equal(felt, DragonFeltWord.Decode(ref reader));
        Assert.Equal(struck, DragonStruckWord.Decode(ref reader));
        Assert.True(felt.Sound && struck.Sound);
        Assert.False((felt with { At = Feet with { X = double.NaN } }).Sound || (felt with { Hard = 9 }).Sound || (felt with { Size = float.NaN }).Sound || (felt with { Seconds = float.NaN }).Sound || (felt with { Nose = float.PositiveInfinity }).Sound || (felt with { Feet = new(500, 0, 0) }).Sound || (felt with { Far = -1 }).Sound || (struck with { Away = Vector3.Zero }).Sound || (struck with { Size = float.NaN }).Sound);
    }

    // ---------------------------------------------------------------------------------------------------------- the screen

    private sealed class Screen : IFeltScreen
    {
        internal WorldPosition? Me = Feet with { Z = Feet.Z + 5 };
        internal JawsSeen Sees = JawsSeen.Drawn;
        internal readonly List<(string Look, WorldPosition At, float Size)> Shown = [];
        internal WorldPosition Mouth = Feet with { Y = 104 };
        internal Vector3 Points = Vector3.UnitZ;
        internal readonly List<(double Metres, double Down)> Shaken = [];
        public WorldPosition? Here() => Me;
        public FlightFeel Wanted { get; set; } = FlightFeel.Full;
        public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way)
        {
            (mouth, way) = (Mouth, Points);
            return Sees;
        }
        public void Once(string look, WorldPosition at, Quaternion turn, float size) => Shown.Add((look, at, size));
        /// <summary>Her fight's looks, each with what it was told; its handle is its place in this list.</summary>
        internal readonly List<(string Look, WorldPosition At, Quaternion Turn, float Number0, float Number7, double? Lasts)> Fight = [];
        internal readonly List<(EntityId Body, Slot Slot)> Worn = [];
        internal readonly List<string> WornLooks = [];
        internal RageSeen Rages = RageSeen.Never;
        public RageSeen Rage(EntityId body) => Rages;
        internal readonly List<VfxHandle> CalledOff = [], Stopped = [];
        internal readonly List<(VfxHandle Look, WorldPosition At)> Moved = [];
        private uint _handles;
        public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts)
        {
            Shown.Add((look, at, size));
            Fight.Add((look, at, turn, number0, number7, lasts));
            return new VfxHandle(++_handles);
        }
        internal readonly List<(string Look, WorldPosition At, float Size, float Number0, float[] Ground, double? Lasts, float Share)> Laid = [];
        public VfxHandle Lies(string look, WorldPosition at, float size, float number0, IReadOnlyList<float> ground, double? lasts, float share)
        {
            Laid.Add((look, at, size, number0, [.. ground], lasts, share));
            return Show(look, at, Quaternion.Identity, size, number0, float.NaN, lasts);
        }
        internal readonly List<(WorldPosition At, double Seconds, float Metres)> Lit = [];
        public void Burns(WorldPosition at, double seconds, float metres) => Lit.Add((at, seconds, metres));
        public VfxHandle Wear(string look, EntityId body, Slot slot)
        {
            Worn.Add((body, slot));
            WornLooks.Add(look);
            return new VfxHandle(++_handles);
        }
        public void CallsOff(VfxHandle look) => CalledOff.Add(look);
        public void Moves(VfxHandle look, WorldPosition at, Quaternion turn) => Moved.Add((look, at));
        public void Stops(VfxHandle look) => Stopped.Add(look);
        internal readonly List<WorldPosition> Doused = [];
        public void Douses(WorldPosition at) => Doused.Add(at);
        public void Shake(double now, double metres, double hertz, double down) => Shaken.Add((metres, down));
        internal readonly List<(Vector3 Way, double Metres, bool Thrown)> Knocks = [];
        public void Knock(double now, Vector3 way, double metres, bool thrown) => Knocks.Add((way, metres, thrown));
        internal double Hardest => Shaken.Count == 0 ? 0 : Shaken.Max(s => s.Metres);
    }

    /// <summary>The main thread works out what goes through the view for itself, and draws nothing (<see cref="ViewAlone"/>): it has to shake and be knocked just as it is by the one that draws her.</summary>
    [Fact]
    public void TheViewIsMovedJustTheSameByTheOneThatDrawsNothing()
    {
        var (shakes, knocks) = (0, 0);
        foreach (var what in Enum.GetValues<DragonDoes>())
            foreach (var hard in (float[])[0.4f, 1])
            {
                Screen draws = new(), sees = new();
                DragonFeels all = new(draws), view = new(sees, viewAlone: true);
                for (var step = 0; step < 12 * 60; step++)
                {
                    foreach (var feels in (DragonFeels[])[all, view])
                    {
                        if (step % 120 == 0 && step < 360) feels.Hear(new DragonFeltWord(what, (DragonPhase)(step / 120), She, Feet, Vector3.UnitX, hard, DragonNumbers.MadeAt) { Seconds = 2, Far = 10, Reach = 19 });
                        if (step == 130) feels.Hear(new DragonLandedWord(She, what, Vector3.UnitX, 0.4f, true));
                        feels.Step(10 + step / 60.0);
                    }
                }
                Assert.True(draws.Shaken.SequenceEqual(sees.Shaken), $"{what} {hard}");
                Assert.Equal(draws.Knocks, sees.Knocks);
                (shakes, knocks) = (shakes + draws.Shaken.Count(s => s.Metres > 0), knocks + draws.Knocks.Count);
            }
        Assert.True(shakes > 1000 && knocks > 10, $"{shakes} {knocks}");
    }

    private static (Screen Screen, DragonFeels Feels) Hears(DragonDoes what, DragonPhase phase = DragonPhase.Now, Action<Screen>? before = null, double seconds = 4, float hard = 1, float size = 1)
    {
        var screen = new Screen();
        before?.Invoke(screen);
        var feels = new DragonFeels(screen);
        feels.Hear(new DragonFeltWord(what, phase, She, Feet, Vector3.UnitX, hard, size));
        for (var t = 0; t < seconds * 60; t++) feels.Step(10 + t / 60.0);
        return (screen, feels);
    }

    [Fact]
    public void ACrashThrowsUpDustAndShakesTheViewAndIsOver()
    {
        var (screen, feels) = Hears(DragonDoes.Crashes);
        Assert.Contains(screen.Shown, s => s.Look == DragonKinds.Crash);
        Assert.InRange(screen.Hardest, 0.3, ViewShakes.Most);
        Assert.Equal(0.56, screen.Shaken.Max(s => s.Down), 3);
        // Away at once in full, then softer, and at the end the view is the player's own again.
        Assert.Equal(screen.Hardest, screen.Shaken[0].Metres);
        Assert.Equal((0, 0), screen.Shaken[^1]);
        Assert.False(feels.Any);
    }

    [Fact]
    public void ASmallerOneThrowsUpAndShakesALittleLess()
    {
        var (full, small) = (Hears(DragonDoes.Crashes).Screen, Hears(DragonDoes.Crashes, size: 0.75f).Screen);
        Assert.InRange(small.Hardest / full.Hardest, 0.85, 0.88);
        Assert.All(full.Shown.Zip(small.Shown), two => Assert.InRange(two.Second.Size / two.First.Size, 0.85, 0.88));
        // What comes out of her jaws goes by her jaws.
        Assert.Equal(0.75, Hears(DragonDoes.Roars, size: 0.75f).Screen.Shown[0].Size / Hears(DragonDoes.Roars).Screen.Shown[0].Size, 3);
    }

    [Fact]
    public void WhoeverIsFarAwayFeelsNothingButSeesIt()
    {
        var near = Hears(DragonDoes.Crashes, before: s => s.Me = Feet with { Z = Feet.Z + 30 }).Screen;
        var far = Hears(DragonDoes.Crashes, before: s => s.Me = Feet with { Z = Feet.Z + 200 }).Screen;
        Assert.InRange(near.Hardest, 0.2, 0.55);
        Assert.Empty(far.Shaken);
        Assert.Equal(near.Shown, far.Shown);
    }

    [Fact]
    public void ThePlayersSwitchCountsForTheViewAlone()
    {
        var (full, calm, off) = (Hears(DragonDoes.Tail).Screen, Hears(DragonDoes.Tail, before: s => s.Wanted = FlightFeel.Calm).Screen, Hears(DragonDoes.Tail, before: s => s.Wanted = FlightFeel.Off).Screen);
        Assert.InRange(calm.Hardest, full.Hardest * 0.3, full.Hardest * 0.4);
        Assert.Empty(off.Shaken);
        Assert.Equal(full.Shown, off.Shown);
        Assert.Equal(0, new DragonFeels(off).Trembles(0));
        Assert.True(new DragonFeels(full).Trembles(0) > 0.03 && new DragonFeels(full).Trembles(60) == 0);
    }

    [Fact]
    public void SheSinksLimbByLimb()
    {
        var early = Hears(DragonDoes.Dazed, DragonPhase.Sign, seconds: 0.4).Screen;
        Assert.Empty(early.Shown);
        // Hand, breast, head, and the wing that slaps down last.
        Assert.Equal([DragonKinds.Crash, DragonKinds.Crash, DragonKinds.Dust, DragonKinds.Slap], Hears(DragonDoes.Dazed, DragonPhase.Sign).Screen.Shown.Select(s => s.Look));
    }

    [Fact]
    public void TheSameMomentSaidTwiceIsShownOnce()
    {
        var screen = new Screen();
        var feels = new DragonFeels(screen);
        for (var i = 0; i < 2; i++) feels.Hear(new DragonFeltWord(DragonDoes.Settles, DragonPhase.Now, She, Feet, default, 1));
        feels.Step(1);
        Assert.Single(screen.Shown);
        feels.Hear(new DragonFeltWord(DragonDoes.Settles, DragonPhase.Now, She, Feet, default, 1));
        feels.Step(2);
        Assert.Equal(2, screen.Shown.Count);
    }

    [Fact]
    public void BothWingsAtOnceAreTwoSwingsAndOneBlow()
    {
        var (one, both) = (new Screen(), new Screen());
        foreach (var (screen, sides) in new[] { (one, new[] { -1 }), (both, [-1, 1]) })
        {
            var feels = new DragonFeels(screen);
            foreach (var side in sides) feels.Hear(Says(DragonDoes.Swipe, DragonPhase.Sign, side * Vector3.UnitX, 1.1f));
            Runs(feels, 10, 11);
            Assert.Equal(sides.Select(_ => DragonKinds.Gathers), screen.Fight.Select(f => f.Look));
            foreach (var side in sides) feels.Hear(Says(DragonDoes.Swipe, DragonPhase.Now, side * Vector3.UnitX, 0.3f));
            Runs(feels, 11.1, 11.5);
            Assert.Equal(sides.Select(side => side < 0 ? 1f : 0), screen.Fight.Where(f => f.Look == DragonKinds.Swipe).Select(f => f.Number7));
        }
        Assert.NotEmpty(one.Shaken);
        Assert.Equal(one.Shaken, both.Shaken);
    }

    [Fact]
    public void WhateverComesDownAtSeveralPlacesAtOnceIsSeenAtEachOfThem()
    {
        foreach (var (what, phase, look) in new[]
        {
            (DragonDoes.Spit, DragonPhase.Sign, DragonKinds.Embers), (DragonDoes.Spit, DragonPhase.Now, DragonKinds.Spat),
            (DragonDoes.Erupts, DragonPhase.Sign, DragonKinds.Seethes), (DragonDoes.Erupts, DragonPhase.Now, DragonKinds.Erupts),
        })
        {
            var screen = new Screen();
            var feels = new DragonFeels(screen);
            foreach (var x in new[] { 0, 5, 5, 10 }) feels.Hear(Says(what, phase, Vector3.UnitZ, 1.5f) with { At = Feet with { X = Feet.X + x } });
            feels.Step(10);
            Assert.Equal([Feet.X, Feet.X + 5, Feet.X + 10], screen.Fight.Where(f => f.Look == look).Select(f => f.At.X));
        }
    }

    [Fact]
    public void ARoarComesOutOfHerJawsOrNotAtAll()
    {
        Assert.Equal(104, Assert.Single(Hears(DragonDoes.Roars).Screen.Shown).At.Y);
        Assert.Empty(Hears(DragonDoes.Roars, before: s => s.Sees = JawsSeen.NotYet).Screen.Shown);
        Assert.Empty(Hears(DragonDoes.Roars, before: s => s.Sees = JawsSeen.Nowhere).Screen.Shown);
    }

    [Fact]
    public void AHailOfArrowsShowsOnlySoManyHits()
    {
        var screen = new Screen();
        var feels = new DragonFeels(screen);
        for (var i = 0; i < 100; i++) feels.Hear(new DragonStruckWord(Feet, Vector3.UnitY, 1, i % 2 == 0));
        feels.Step(1);
        Assert.Equal(DragonFeels.HitsASecond, screen.Shown.Count);
        Assert.Equal([DragonKinds.Glances, DragonKinds.Hit], screen.Shown.Select(s => s.Look).Distinct().Order());
        feels.Hear(new DragonStruckWord(Feet, Vector3.UnitY, 1, true));
        feels.Step(2.1);
        Assert.Equal(DragonFeels.HitsASecond + 1, screen.Shown.Count);
        Assert.Empty(screen.Shaken);
    }

    [Fact]
    public void HoweverMuchComesTogetherTheViewStaysWhereItIsMeantToBe()
    {
        var shakes = new ViewShakes();
        for (var i = 0; i < 20; i++) shakes.Add(new(0.3, 1, 5, 50, Down: 0.3), 1, 0);
        Assert.Equal(ViewShakes.Most, shakes.At(0).Metres);
        Assert.Equal(0.3, shakes.Push(0), 3);
        Assert.Equal(0, shakes.Push(0));
        Assert.Equal(0, shakes.At(1).Metres);
        Assert.False(shakes.Any);
    }

    [Fact]
    public void WhenTheModGoesTheViewIsThePlayersOwn()
    {
        var (screen, feels) = Hears(DragonDoes.Crashes, seconds: 0.2);
        Assert.True(screen.Shaken[^1].Metres > 0);
        feels.End();
        Assert.Equal((0, 0), screen.Shaken[^1]);
        Assert.False(feels.Any);
    }
}
