// SPDX-License-Identifier: MIT
// The fire a rider holds back: what sets it off, how much of it comes for how long they held it, and what everybody sees of it.
using System.Numerics;
using Kiln;
using Xunit;
using static WarHorse.Tests.FakeOwn;

namespace WarHorse.Tests;

public sealed class OwnChargeTests
{
    private const double Step = 1 / 30.0;

    /// <summary>One charge by itself, and what it did in each step.</summary>
    private sealed class Held
    {
        internal readonly OwnCharge Charge = new();
        internal readonly List<(double From, double For)> Fires = [];
        internal double Clock;

        internal Held Says(params OwnWord[] words)
        {
            foreach (var word in words) Charge.Hear(word);
            return this;
        }

        internal Held For(double seconds, bool can = true)
        {
            for (var end = Clock + seconds; Clock < end - 1e-9; Clock += Step)
            {
                var burnt = Charge.Fires;
                Charge.Step(Step, can);
                Assert.False(Charge.Fires && Charge.Charges);
                if (Charge.Fires && !burnt) Fires.Add((Clock, 0));
                if (Charge.Fires) Fires[^1] = Fires[^1] with { For = Clock - Fires[^1].From + Step };
            }
            return this;
        }
    }

    /// <summary>Holding right click charges it, letting go fires nothing.</summary>
    [Theory]
    [InlineData(0.1)]
    [InlineData(0.6)]
    [InlineData(1.6)]
    [InlineData(4)]
    public void LettingGoFiresNothing(double seconds)
    {
        var held = new Held().Says(OwnWord.Aims).For(seconds);
        Assert.Equal((true, true, false), (held.Charge.Aims, held.Charge.Charges, held.Charge.Fires));
        held.Says(OwnWord.Rests).For(Step);
        Assert.Equal((false, false, false), (held.Charge.Aims, held.Charge.Charges, held.Charge.Fires));
        Assert.Empty(held.For(3).Fires);
        // Both words before one step, and pressed again within one: two charges, and the second begins from nothing.
        Assert.Empty(held.Says(OwnWord.Aims, OwnWord.Rests).For(1).Fires);
        held.Says(OwnWord.Aims).For(1).Says(OwnWord.Rests, OwnWord.Aims).For(3 * Step);
        Assert.Equal((true, false), (held.Charge.Charges, held.Charge.Fires));
        Assert.InRange(held.Charge.Held, 0, 3 * Step);
    }

    /// <summary>"Holding right click charges, holding left click while holding right click fires": it burns for as long as both are down, whichever of them they let go of.</summary>
    [Theory]
    [InlineData(0.6)]
    [InlineData(1.7)]
    public void ItBurnsAsLongAsBothAreDown(double seconds)
    {
        foreach (var first in new[] { OwnWord.Rests, OwnWord.Stops })
        {
            var held = new Held().Says(OwnWord.Aims).For(seconds).Says(OwnWord.Fires).For(Step);
            Assert.Equal((true, false, true), (held.Charge.Aims, held.Charge.Charges, held.Charge.Fires));
            var (reaches, hot) = (held.Charge.Reaches, held.Charge.Hot);
            held.For(8);
            // What the charge gave stays as it was to the end.
            Assert.Equal((true, reaches, hot), (held.Charge.Fires, held.Charge.Reaches, held.Charge.Hot));
            held.Says(first).For(1);
            var (from, lasts) = Assert.Single(held.Fires);
            Assert.InRange(from, seconds - Step, seconds + 2 * Step);
            Assert.InRange(lasts, 8 - Step, 8 + 3 * Step);
            // Whoever still aims gathers the next one; and the other key, still down from this one, is no press.
            var aims = first == OwnWord.Stops;
            Assert.Equal((aims, aims), (held.Charge.Aims, held.Charge.Charges));
            Assert.Single(held.For(3).Fires);
        }
    }

    [Fact]
    public void ATapIsShortAndALittleTooEarlyIsNotTooLate()
    {
        // However short they pressed it: flames, and not only a flash.
        var held = new Held().Says(OwnWord.Aims).For(1).Says(OwnWord.Fires, OwnWord.Stops).For(1);
        Assert.InRange(Assert.Single(held.Fires).For, OwnNumbers.FireLeast - Step, OwnNumbers.FireLeast + 2 * Step);
        Assert.True(held.Charge.Aims);
        held = new Held().Says(OwnWord.Aims).For(1).Says(OwnWord.Fires).For(0.1).Says(OwnWord.Rests).For(2);
        Assert.InRange(Assert.Single(held.Fires).For, OwnNumbers.FireLeast - Step, OwnNumbers.FireLeast + 2 * Step);
        // Before she can: held on to it comes as soon as she can, also when both went down at once; let go of again it is nothing.
        foreach (var early in new[] { 0, 0.3 })
        {
            held = new Held().Says(OwnWord.Aims).For(early).Says(OwnWord.Fires).For(3);
            Assert.InRange(Assert.Single(held.Fires).From, DragonCharge.Ready - Step, DragonCharge.Ready + 3 * Step);
            Assert.True(held.Charge.Fires);
            Assert.Empty(new Held().Says(OwnWord.Aims).For(early).Says(OwnWord.Fires).For(0.1).Says(OwnWord.Stops).For(3).Fires);
            Assert.Empty(new Held().Says(OwnWord.Aims).For(early).Says(OwnWord.Fires).For(0.1).Says(OwnWord.Rests).For(3).Fires);
        }
        // The other key alone is none.
        Assert.Empty(new Held().Says(OwnWord.Fires).For(1).Says(OwnWord.Aims).For(1).Fires);
        // While her jaws shut after one fire they press for the next: it gathers first, and comes when it can.
        held = new Held().Says(OwnWord.Aims).For(1).Says(OwnWord.Fires).For(2).Says(OwnWord.Stops).For(0.1).Says(OwnWord.Fires).For(3);
        Assert.Equal(2, held.Fires.Count);
        Assert.InRange(held.Fires[1].From - held.Fires[0].From - held.Fires[0].For, OwnNumbers.ShutsJaws + DragonCharge.Ready - 2 * Step, OwnNumbers.ShutsJaws + DragonCharge.Ready + 4 * Step);
    }

    [Fact]
    public void WhatSheCantSheDoesnt()
    {
        // Out of breath, on her way to the ground, in a roll: what gathers is gone, and with the key still down it begins anew.
        var held = new Held().Says(OwnWord.Aims).For(1).For(0.5, can: false);
        Assert.Equal((false, false, false), (held.Charge.Aims, held.Charge.Charges, held.Charge.Fires));
        held.For(Step);
        Assert.Equal((true, true), (held.Charge.Aims, held.Charge.Charges));
        Assert.InRange(held.Charge.Held, 0, Step);
        held.For(2).Says(OwnWord.Fires).For(0.3).For(1, can: false);
        Assert.InRange(Assert.Single(held.Fires).For, 0.3 - Step, 0.3 + Step);
        // Both are still down when she can again: it gathers, but only a new press lights it. Or she would spit at every bit of breath that comes back.
        held.For(3);
        Assert.Equal((1, true), (held.Fires.Count, held.Charge.Charges));
        Assert.Equal(2, held.Says(OwnWord.Stops, OwnWord.Fires).For(1).Fires.Count);
        held.Says(OwnWord.Rests).For(2);
        // Whoever held the key is gone.
        held.Says(OwnWord.Aims).For(1);
        held.Charge.Forgets();
        held.For(3);
        Assert.Equal((2, false), (held.Fires.Count, held.Charge.Aims));
    }

    /// <summary>The map is opened with the keys held: what gathers comes to nothing, now and when the map is shut; and what burns is over, whatever is still down.</summary>
    [Fact]
    public void WhereNobodyReadsTheKeysItIsOver()
    {
        var held = new Held().Says(OwnWord.Aims).For(1.2).Says(OwnWord.Breaks).For(Step);
        Assert.Equal((false, false, false), (held.Charge.Aims, held.Charge.Charges, held.Charge.Fires));
        Assert.Empty(held.For(3).Says(OwnWord.Rests).For(1).Fires);
        // Pressed a little too early, and broken off before she could.
        Assert.Empty(new Held().Says(OwnWord.Aims).For(0.3).Says(OwnWord.Fires, OwnWord.Breaks).For(3).Fires);
        var longer = new Held().Says(OwnWord.Aims).For(1).Says(OwnWord.Fires).For(4);
        Assert.True(longer.Charge.Fires);
        longer.Says(OwnWord.Breaks).For(Step);
        Assert.Equal((false, false), (longer.Charge.Fires, longer.Charge.Aims));
        // The next press is one like any other.
        Assert.True(longer.For(1).Says(OwnWord.Aims).For(1).Charge.Charges);
    }

    /// <summary>It reaches farther the longer it is held. Today's 80 metres at the least twice; and waiting is worth it.</summary>
    [Fact]
    public void TheLongerItIsHeldTheMoreOfItThereIs()
    {
        OwnCharge After(double seconds) => new Held().Says(OwnWord.Aims).For(seconds).Charge;
        (double Reaches, double Hot)? before = null;
        foreach (var seconds in new[] { 0.2, 0.5, 0.8, 1.1, 1.4, 1.7 })
        {
            var charge = After(seconds);
            var now = (charge.Reaches, charge.Hot);
            if (before is { } less && seconds > DragonCharge.Ready + Step) Assert.True(now.Reaches > less.Reaches && now.Hot > less.Hot, $"{seconds}: {less} {now}");
            before = now;
        }
        Assert.Equal((OwnNumbers.ReachMost, OwnNumbers.HotMost), before);
        Assert.Equal((OwnNumbers.ReachMost, OwnNumbers.HotMost), (After(9).Reaches, After(9).Hot));
        Assert.Equal((OwnNumbers.ReachLeast, 1.0), (After(0.2).Reaches, After(0.2).Hot));
        Assert.True(OwnNumbers.ReachLeast >= 2 * 80);
    }

    // ------------------------------------------------------------------------------------------------------ in a flight

    /// <summary>High over level land and straight at a wall so many metres before her: what the shortest and the longest do there.</summary>
    [Theory]
    [InlineData(0.6, 150, true)]
    [InlineData(0.6, 200, false)]
    [InlineData(1.7, 205, true)]
    [InlineData(1.7, 250, false)]
    public void ItGetsAsFarAsItSays(double seconds, float away, bool gets)
    {
        var game = Flying();
        game.High = (_, _) => 0;
        // Standing in the air, looking straight on.
        game.Hold(-1, 0, PlayerInputButtons.Sprint).Pitch = 0;
        game.Run(8);
        Assert.True(game.Dragon.Velocity.Length() < 2);
        game.WallAt = game.Dragon.At.Z + 5 + away;
        game.Aims(true).Run(seconds);
        Assert.Equal((false, 1), (game.Dragon.Jet, game.Dragon.Gathered.Count(g => g.Phase == DragonPhase.Sign && g.Held < 0.1)));
        // The mark says beforehand whether it does.
        Assert.Equal(gets ? OwnMark.Wall : OwnMark.Far, game.Views[^1].Mark);
        game.Shoots(keeps: true).Run(OwnNumbers.DrawsFor + 2 * Step);
        Assert.True(game.Dragon.JetBurns);
        Assert.Equal((float)double.Lerp(OwnNumbers.ReachLeast, OwnNumbers.ReachMost, OwnCharge.Of(seconds)), game.Dragon.Breath!.Value.Reach, 3f);
        var began = game.Clock;
        game.Run(4, () => game.Struck.Count > 0);
        Assert.Equal(gets, game.Struck.Count > 0);
        // What the screens draw reaches as far as what it strikes.
        if (gets) Assert.InRange(game.Clock - began, away / OwnNumbers.JetSpeed - 0.2, away / OwnNumbers.JetSpeed + 0.1);
        if (gets) Assert.Equal((float)game.WallAt.Value, Off(game.Struck[0].At).Z, 0.5f);
        Assert.Equal(DragonPhase.Now, game.Dragon.Gathered[^1].Phase);
    }

    /// <summary>
    /// A whole breath in one go: some twelve seconds, fewer where she stands in the air, which takes of the same breath, and a few more while she only glides. Her jaws, what every screen hears of the jet, the end of it on the ground, the fire there and the bar go on to the last of it.
    /// </summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(-1, true)]
    public void AWholeBreathInOneGo(int forward, bool sprint)
    {
        var game = Flying();
        game.Hold(forward, 0, sprint ? PlayerInputButtons.Sprint : default).Run(4);
        game.Aims(true).Pitch = -45;
        game.Run(DragonCharge.Full + 0.1);
        game.Shoots(true).Run(OwnNumbers.DrawsFor + 3 * Step);
        Assert.True(game.Dragon.JetBurns);
        var (reach, struck, share, began, from) = (game.Dragon.Breath!.Value.Reach, game.Struck.Count, game.Ride.Wind.Share, game.Clock, game.Dragon.At);
        double without = 0, longest = 0;
        HashSet<string> shown = [];
        while (game.Dragon.JetBurns && game.Clock - began < 30)
        {
            game.Run(Step);
            if (!game.Dragon.JetBurns) break;
            Assert.Equal(reach, game.Dragon.Breath!.Value.Reach);
            Assert.True(game.Views[^1].Burns || game.Clock - began < 0.3, $"{game.Clock - began:0.0} s");
            // The clip with her breath in it is never played to its end: then her throat would stand still.
            shown.Add(game.Ride.Looks.Clip.Shown);
            without = game.Ride.Looks.Clip.Shown.EndsWith("_on", StringComparison.Ordinal) ? without + Step : 0;
            longest = Math.Max(longest, without);
            Assert.True(game.Ride.Wind.Share <= share + 1e-6);
            share = game.Ride.Wind.Share;
        }
        var lasted = game.Clock - began;
        var told = $"{lasted:0.0} s, {game.Struck.Count - struck} steps with an end, {longest:0.0} s in one clip, {string.Join(' ', shown)}, {(game.Dragon.At - from).Length():0} m";
        Assert.True(lasted > 2 * FakeOwn.Burst && lasted < OwnNumbers.FireLasts + 3 && game.Ride.Wind.Spent, told);
        Assert.True(longest < 5.7 && shown.Any(s => !s.EndsWith("_on", StringComparison.Ordinal)), told);
        Assert.True((game.Struck.Count - struck) * Step > lasted - 1, told);
    }

    /// <summary>What everybody hears of it: that it gathers, again every second, and once how it ended.</summary>
    [Fact]
    public void EverybodyHearsThatItGathersAndHowItEnds()
    {
        var game = Flying();
        var her = game.Dragon;
        game.Aims(true).Run(3.5);
        Assert.Equal(4, her.Gathered.Count);
        Assert.All(her.Gathered.Select((g, i) => (g, i)), one => Assert.True(one.g.Phase == DragonPhase.Sign && Math.Abs(one.g.Held - one.i) < 0.15, $"{one.i}: {one.g}"));
        Assert.True(game.Views[^1].Charges && !game.Views[^1].Burns);
        game.Shoots(keeps: true).Run(0.2);
        Assert.Equal((DragonPhase.Now, 5), (her.Gathered[^1].Phase, her.Gathered.Count));
        Assert.InRange(her.Gathered[^1].Held, 3.4, 3.6);
        Assert.True(!game.Views[^1].Charges && game.Views[^1].Burns);
        game.Aims(false).Run(6);
        her.Gathered.Clear();
        game.Aims(true).Run(0.8).Aims(false).Run(1);
        Assert.Equal([DragonPhase.Sign, DragonPhase.Over], her.Gathered.Select(g => g.Phase));
        Assert.False(her.Jet);
        // In a roll, and when they let go of her, it is broken off, and said so.
        her.Gathered.Clear();
        game.Aims(true).Run(0.6);
        game.Hold(1, 1).Run(0.1);
        game.Hold(1).Run(0.1);
        game.Hold(1, 1).Run(0.2);
        Assert.Equal([DragonPhase.Sign, DragonPhase.Over], her.Gathered.Select(g => g.Phase));
        game.Hold(1).Run(6);
        Assert.Equal(DragonPhase.Sign, her.Gathered[^1].Phase);
        game.All.Stop(Ann);
        game.Run(0.2);
        Assert.Equal((DragonPhase.Over, false), (her.Gathered[^1].Phase, her.Jet));
    }

    /// <summary>All of it burns twice as hot, in the same time.</summary>
    [Fact]
    public void AllOfItHurtsMore()
    {
        double Takes(double seconds)
        {
            var game = Flying();
            var ground = Home.Y + game.Dragon.Feet.Y - 30;
            game.High = (_, _) => ground;
            game.Hold(-1, 0, PlayerInputButtons.Sprint).Pitch = -45;
            game.Run(8);
            var place = game.Dragon.At + OwnAiming.Of(game.Yaw, 0) * 30;
            place.Y = (float)(ground - Home.Y);
            game.Near.Add((new(50), World(place), OwnFoeKind.Ordinary));
            var (side, up) = OwnAiming.Angles(Vector3.Normalize(place - OwnCamera.AimsRound(game.Dragon.At, game.Dragon.Attitude, game.Dragon.Size)));
            (game.Yaw, game.Pitch) = (side, up);
            game.Aims(true).Run(seconds).Burns(2).Run(6);
            return game.Burnt.Sum(b => b.Burn.Share);
        }
        var (least, most) = (Takes(0.55), Takes(1.8));
        Assert.True(least > 0.1 && most > 1.6 * least, $"{least:0.00} {most:0.00}");
    }

    // ------------------------------------------------------------------------------------------------------ on the screens

    private sealed class Screen : IChargeScreen
    {
        internal JawsSeen Sees = JawsSeen.Drawn;
        internal Vector3 At;
        internal bool Knows = true;
        internal readonly Dictionary<VfxHandle, (string Look, WorldPosition At, float Size, BreathTold Told)> Now = [];
        internal int Began, Ended;
        private uint _ids;

        public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way)
        {
            (mouth, way) = (new(At.X, At.Y, At.Z + 5), Vector3.UnitZ);
            return Sees;
        }

        public (WorldPosition At, Quaternion Turn)? Neck(EntityId body) => Knows ? (new(At.X, At.Y, At.Z + 3), Quaternion.Identity) : null;

        public VfxHandle Begin(string look, WorldPosition at, Quaternion turn, float size, in BreathTold told)
        {
            Began++;
            VfxHandle one = new(++_ids);
            Now[one] = (look, at, size, told);
            return one;
        }

        public void Tell(VfxHandle look, WorldPosition at, Quaternion turn, in BreathTold told) => Now[look] = Now[look] with { At = at, Told = told };

        public void End(VfxHandle look, bool atOnce)
        {
            Assert.True(atOnce && Now.Remove(look));
            Ended++;
        }

        internal BreathTold Told => Now.Values.First().Told;
    }

    private static readonly EntityId She = new(7);

    private static (Screen, DragonCharges, Action<double>) Shows()
    {
        var screen = new Screen();
        var charges = new DragonCharges(screen);
        var now = 100.0;
        return (screen, charges, seconds => { for (var end = now + seconds; now < end - 1e-9; now += 1 / 60.0) charges.Step(now); });
    }

    [Fact]
    public void BothLooksGoWithHerAndEndTogether()
    {
        var (screen, charges, run) = Shows();
        charges.Hear(new(She, DragonPhase.Sign, 0, 0.75f));
        run(0.3);
        Assert.Equal([DragonKinds.Charge, DragonKinds.Neck], screen.Now.Values.Select(n => n.Look));
        Assert.All(screen.Now.Values, n => Assert.Equal((0.75f, screen.Told), (n.Size, n.Told)));
        Assert.InRange(screen.Told.Far, 0.5, 0.65);
        screen.At = new(4, 5, 6);
        run(0.3);
        Assert.Equal([11.0, 9.0], screen.Now.Values.Select(n => n.At.Z));
        Assert.InRange(screen.Told.Far, 1.05, 1.2);
        // The server says it again, a little late: nothing jumps.
        charges.Hear(new(She, DragonPhase.Sign, 0.5f, 0.75f));
        var far = screen.Told.Far;
        run(1 / 60.0);
        Assert.InRange(screen.Told.Far - far, 0, 0.05);
        // A long time off it is set right.
        charges.Hear(new(She, DragonPhase.Sign, 3, 0.75f));
        run(1 / 60.0);
        Assert.Equal(3, screen.Told.Far);
        // Let go: it flashes, goes out, and both are gone.
        charges.Hear(new(She, DragonPhase.Now, 3, 0.75f));
        run(0.1);
        Assert.True(screen.Told.Down > 0);
        run(0.3);
        Assert.Equal((2, 2, false), (screen.Began, screen.Ended, charges.Any));
    }

    [Fact]
    public void BrokenOffSmokeIsLeftAndASilentServerIsTheSame()
    {
        var (screen, charges, run) = Shows();
        charges.Hear(new(She, DragonPhase.Sign, 0));
        run(1);
        charges.Hear(new(She, DragonPhase.Over, 1));
        run(0.6);
        Assert.True(screen.Told.Down < 0);
        // A new one while that hangs in the air begins from nothing.
        charges.Hear(new(She, DragonPhase.Sign, 0));
        run(1 / 30.0);
        Assert.Equal((4, 2, 0f), (screen.Began, screen.Ended, screen.Told.Down));
        run(DragonCharges.Silence + DragonCharge.SmokesFor + 0.2);
        Assert.Equal((4, 4, false), (screen.Began, screen.Ended, charges.Any));
        // An end nobody has seen the beginning of is nothing.
        charges.Hear(new(She, DragonPhase.Now, 2));
        run(0.1);
        Assert.Equal((4, false), (screen.Began, charges.Any));
    }

    [Fact]
    public void WhoSeesHerOnlyLaterSeesIt()
    {
        var (screen, charges, run) = Shows();
        screen.Sees = JawsSeen.Nowhere;
        charges.Hear(new(She, DragonPhase.Sign, 0));
        run(0.4);
        Assert.Empty(screen.Now);
        (screen.Sees, screen.Knows) = (JawsSeen.Drawn, false);
        run(0.4);
        Assert.InRange(Assert.Single(screen.Now).Value.Told.Far, 1.2, 1.35);
        // For a moment nobody knows: it stays where it was. And out of the picture there is nothing of it.
        screen.Sees = JawsSeen.NotYet;
        run(0.1);
        Assert.Single(screen.Now);
        screen.Sees = JawsSeen.Nowhere;
        run(0.1);
        Assert.Empty(screen.Now);
        // Nonsense is not drawn.
        foreach (var odd in new[] { new DragonChargeWord(EntityId.None, DragonPhase.Sign, 0), new(She, (DragonPhase)9, 0), new(She, DragonPhase.Sign, float.NaN), new(She, DragonPhase.Sign, -1), new(She, DragonPhase.Sign, 0, 90) }) Assert.False(odd.Sound);
        charges.End();
        Assert.False(charges.Any);
    }

    [Fact]
    public void ItsWordArrivesAsItWas()
    {
        var word = new DragonChargeWord(She, DragonPhase.Now, 1.25f, 0.75f);
        var w = new NetWriter();
        word.Encode(w);
        NetReader r = new(w.ToArray());
        Assert.Equal(word, DragonChargeWord.Decode(ref r));
        Assert.True(word.Sound);
        // And no reach of hers is too long to be drawn.
        Assert.True(new DragonAimWord(She, new(0, 0, (float)OwnNumbers.ReachMost), FireEnds.Air).Sound && new DragonBreathWord(She, DragonPhase.Now, 1, (float)OwnNumbers.ReachMost, default, Vector3.UnitZ, null).Sound);
    }

    // ------------------------------------------------------------------------------------------------------ for their eyes

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    public void TheBarFillsAndTheirFirstFlightsSayWhatLightsIt(string language)
    {
        var painter = new OwnDragonPainter(key => Texts.Get(language, key));
        var flies = new OwnDragonView { Phase = OwnDragonShows.Flies, Stamina = 255 };
        foreach (var learns in new[] { false, true })
        {
            var model = new OwnDragonModel();
            void Steps(double seconds, bool charges) { for (var t = 0.0; t < seconds - 1e-9; t += 1 / 60.0) model.Step(flies with { Charges = charges, Learns = learns }, 1 / 60.0); }
            List<string> Words()
            {
                var pen = new WildHudTests.Pen();
                painter.Charge(pen, model, 960, 540);
                // In the middle, under the mark.
                Assert.All(pen.All, d => Assert.True(d.At.Y > 540 + OwnDragonPainter.MarkSize / 2 && Math.Abs(d.At.X + d.At.Width / 2 - 960) < 200, $"{language}: {d}"));
                return [.. pen.All.Where(d => d.Kind == "words").Select(d => d.Words)];
            }
            Steps(1, false);
            Assert.Equal((0.0, 0.0), (model.Charge, model.Held));
            Steps(0.4, true);
            Assert.InRange(model.Held, 0.22, 0.26);
            Assert.Equal((1.0, 0.0, 0.0), (model.Charge, model.Ready, model.Full));
            Steps(0.4, true);
            Assert.Equal((1.0, 0.0), (model.Ready, model.Full));
            Assert.Equal(learns ? 1 : 0, Words().Count);
            if (learns) Assert.Contains(Texts.Get(language, "key/attack"), Words()[0], StringComparison.Ordinal);
            Steps(2, true);
            Assert.Equal((1.0, 1.0), (model.Held, model.Full));
            // It stays as full as it was while it goes, and the next one begins from nothing.
            Steps(0.1, false);
            Assert.True(model.Charge is > 0 and < 1 && model.Held == 1);
            Steps(0.5, false);
            Assert.Equal(0, model.Charge);
            Steps(0.1, true);
            Assert.InRange(model.Held, 0, 0.08);
        }
        // Which key it is stands with the others, by what the game calls it: a button of the mouse nobody can know.
        var row = painter.Rows(_ => null).Single(r => r.Does == Texts.Get(language, "own-dragon/fire"));
        Assert.Equal([(Texts.Get(language, "key/block"), false), (Texts.Get(language, "key/attack"), false)], row.Keys.Select(k => (k.Says, k.Known)));
        Assert.True(row.Together);
    }
}
