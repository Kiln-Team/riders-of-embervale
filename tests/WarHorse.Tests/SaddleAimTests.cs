// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using System.Text;
using System.Text.Json;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

public sealed class SaddleAimTests
{
    private const double Step = 1 / 60.0;
    private readonly AimSeat _seat = new();

    private void Go(string pose, AimArms arms = AimArms.None, double aside = 0, double up = 0, int steps = 1)
    {
        for (var i = 0; i < steps; i++) _seat.Step(new AimStep(Step, pose, arms, aside, up));
    }

    private int Until(string pose, AimArms arms, Func<bool> done)
    {
        for (var i = 1; i < 200; i++)
        {
            Go(pose, arms);
            if (done()) return i;
        }
        return -1;
    }

    // ------------------------------------------------------------------------------------------------------------ seat

    [Fact]
    public void AtAStandTheWeaponGoesUpAndDownAtOnce()
    {
        Go("saddle", steps: 30);
        Assert.Null(_seat.Body);
        Go("saddle", AimArms.Bow);
        Assert.Equal(("saddle_aims", "saddle_aim_bow_0_0"), (_seat.Body, _seat.Held));
        Go("saddle");
        Assert.Equal((null, null), (_seat.Body, _seat.Held));
    }

    [Fact]
    public void OnTheWayTheBodyGoesOverWhereTheSeatBeginsInTheStride()
    {
        foreach (var (pose, stride) in AimSeat.Strides)
            for (var begins = 0; begins < 70; begins += 7)
            {
                var seat = new AimSeat();
                void Go(AimArms arms) => seat.Step(new AimStep(Step, pose, arms, 0, 0));
                Go(AimArms.None);                                              // the riding clip begins in this step
                var steps = 0;
                for (; steps < begins; steps++) Go(AimArms.None);
                var waits = 0;
                for (; seat.Body is null; waits++, steps++) Go(AimArms.Bow);
                Assert.True(waits * Step <= stride / 3 + Step * 1.01, $"{pose}: {waits} steps");
                var third = int.Parse(seat.Body![^1..]);
                var behind = (steps * Step / stride - third / 3.0 + 10.5) % 1 - 0.5;
                Assert.True(behind * stride is >= -1e-6 and <= Step * 1.01, $"{pose} after {begins}: {seat.Body} is {behind * stride * 1000:f0} ms behind the horse");
                Assert.NotNull(seat.Held);

                for (var i = 0; i < 20; i++, steps++) Go(AimArms.Bow);
                Go(AimArms.None);
                steps++;
                Assert.Null(seat.Held);                                        // the arms at once, the body with the next stride
                for (; seat.Body is not null; steps++) Go(AimArms.None);
                var late = (steps * Step / stride + 0.5) % 1 - 0.5;
                Assert.True(late * stride is >= -1e-6 and <= Step * 1.01, $"{pose} after {begins}: back {late * stride * 1000:f0} ms into a stride");
            }
    }

    [Fact]
    public void ANewGaitBringsItsSeatInTheSameStep()
    {
        Go("saddle", AimArms.Staff, steps: 5);
        Go("saddle_walk", AimArms.Staff);
        Assert.Equal(("saddle_aims_walk_0", "saddle_aim_staff_0_0"), (_seat.Body, _seat.Held));
        Go("saddle_canter_left", AimArms.Staff, steps: 9);
        Assert.Equal("saddle_aims_canter_left_0", _seat.Body);
        Go("saddle_jump", AimArms.Staff);
        Assert.Equal("saddle_aims_jump", _seat.Body);
        Go("saddle", AimArms.Staff);
        Assert.Equal("saddle_aims", _seat.Body);
    }

    [Fact]
    public void AMoveThatPlaysOnceIsNotBrokenIntoAndNotCutOff()
    {
        Go("saddle_stop", steps: 10);
        Go("saddle_stop", AimArms.Bow, steps: 20);
        Assert.Equal((null, null), (_seat.Body, _seat.Held));                  // the seat would begin the move again
        Go("saddle", AimArms.Bow);
        Assert.Equal("saddle_aims", _seat.Body);
        Go("saddle_land_run", AimArms.Bow, steps: 5);
        Go("saddle_land_run", steps: 5);
        Assert.Equal(("saddle_aims_land_run", null), (_seat.Body, _seat.Held));
        Go("saddle_canter");
        Assert.Equal("saddle_aims_canter_0", _seat.Body);                      // the riding clip would begin a second time under the arms
        Assert.True(Until("saddle_canter", AimArms.None, () => _seat.Body is null) <= 41);
    }

    [Fact]
    public void WhereTheHorseRearsTheWeaponIsDown()
    {
        Go("saddle", AimArms.Bow, steps: 5);
        Go("saddle_rear", AimArms.Bow, steps: 5);
        Assert.Equal((null, null), (_seat.Body, _seat.Held));
        Go("saddle", AimArms.Bow);
        Assert.Equal(("saddle_aims", "saddle_aim_bow_0_0"), (_seat.Body, _seat.Held));
    }

    // ------------------------------------------------------------------------------------------------------------ look

    [Theory]
    [InlineData(0, 0, "0_0")]
    [InlineData(28, 5, "r30_0")]
    [InlineData(-61, -20, "l60_d30")]
    [InlineData(95, 40, "r90_u35")]
    [InlineData(-135, 0, "l90_0")]
    [InlineData(170, 0, "r90_0")]
    public void TheWeaponPointsWhereTheyLook(double aside, double up, string way)
    {
        Go("saddle", AimArms.Bow, aside, up);
        Assert.Equal("saddle_aim_bow_" + way, _seat.Held);
    }

    [Fact]
    public void AHandThatTremblesMovesNothing()
    {
        Go("saddle", AimArms.Bow, 14);
        for (var i = 0; i < 20; i++)
        {
            Go("saddle", AimArms.Bow, i % 2 == 0 ? 11 : 19);
            Assert.Equal("saddle_aim_bow_0_0", _seat.Held);
        }
        Go("saddle", AimArms.Bow, 21);
        Assert.Equal("saddle_aim_bow_r30_0", _seat.Held);
    }

    [Fact]
    public void NobodyTurnsRoundInTheSaddle()
    {
        Go("saddle", AimArms.Bow, 90);
        for (var a = 90; a < 220; a += 5)
        {
            Go("saddle", AimArms.Bow, Math.IEEERemainder(a, 360));
            Assert.Equal("saddle_aim_bow_r90_0", _seat.Held);                  // over the tail and a good way on
        }
        Go("saddle", AimArms.Bow, -135);
        Assert.Equal("saddle_aim_bow_l90_0", _seat.Held);
    }

    [Fact]
    public void AWandIsNotHeldUpButTurnsWithTheLook()
    {
        Go("saddle_canter", AimArms.Wand, 5, steps: 50);
        Assert.Equal((null, null, SaddleAim.Lower), (_seat.Body, _seat.Held, _seat.Turned));               // the riding clip is theirs, and ahead is no turn
        Go("saddle_canter", AimArms.Wand, 62, 40);
        Assert.Equal((null, null, "saddle_aim_turn_r60"), (_seat.Body, _seat.Held, _seat.Turned));
        Go("saddle_canter", AimArms.Wand, 48);
        Assert.Equal("saddle_aim_turn_r60", _seat.Turned);
        Go("saddle_canter", AimArms.Wand, 95);
        Go("saddle_canter", AimArms.Wand, -170);
        Assert.Equal("saddle_aim_turn_r90", _seat.Turned);
        Go("saddle_canter", AimArms.Wand, -100);
        Assert.Equal("saddle_aim_turn_l90", _seat.Turned);
        Go("saddle_canter", AimArms.Bow, steps: 20);
        Assert.Equal(("saddle_aim_bow_0_0", null), (_seat.Held, _seat.Turned));
        Go("saddle_canter", AimArms.Wand);
        Assert.Equal((null, SaddleAim.Lower), (_seat.Held, _seat.Turned));
    }

    // ------------------------------------------------------------------------------------------------------- what is told

    private static readonly FrozenSet<uint> Poses = new uint[] { 1, 2 }.ToFrozenSet();
    private static readonly FrozenDictionary<uint, AimCast> Singles = new Dictionary<uint, AimCast> { [50] = AimCast.Beam, [51] = AimCast.Raised, [52] = AimCast.None }.ToFrozenDictionary();
    /// <summary>Every state of ours with a number of its own.</summary>
    private static readonly FrozenDictionary<string, uint> Ids = SaddleAim.States.Select((s, i) => (s.Name, Id: 1000 + (uint)i)).ToFrozenDictionary(s => s.Name, s => s.Id);
    private static readonly AimLayers Layers = new(Ids);
    private static readonly uint BowUp = Ids["saddle_aim_bow_0_0"], StaffUp = Ids["saddle_aim_staff_0_0"], StaffLeft = Ids["saddle_aim_staff_l30_u35"], BowDown = Ids[SaddleAim.Lower], StaffDown = Ids[SaddleAim.LowerStaff],
        Beam = Ids["saddle_aim_beam_0_0"], BeamLeft = Ids["saddle_aim_beam_l30_u35"], Raised = Ids["saddle_aim_high_0"], RaisedLeft = Ids["saddle_aim_high_l30"], CastDown = Ids[SaddleAim.LowerCast];

    [Theory]
    [InlineData(0u, 0u, 1u)]         // the game stands them up for the aim: the riding clip stays
    [InlineData(10u, 0u, 10u)]
    [InlineData(10u, 1u, 10u)]       // Kiln seats them again, and the seat goes on to the end of its stride
    [InlineData(0u, 1u, 0u)]
    [InlineData(10u, 99u, 0u)]       // an action of the game keeps its own clip
    [InlineData(0u, 99u, 0u)]
    [InlineData(10u, 50u, 10u)]      // but a bolt or a meteor from the staff: the game's move for it stands up on the horse
    [InlineData(0u, 50u, 1u)]
    [InlineData(0u, 52u, 1u)]        // and the wand's own spell
    public void TheBodyIsTheirsOnlyWhileTheySit(uint seat, uint action, uint shown)
    {
        Assert.Equal(shown, new AimTold(1, seat, 0).BodyFor(action, Poses, Singles));
        Assert.Equal(0u, AimTold.Off.BodyFor(action, Poses, Singles));
    }

    [Fact]
    public void AWeaponThatIsUpStaysUpAndIsLoweredOnce()
    {
        foreach (var casts in new[] { false, true })
        {
            Assert.Equal(BowUp, Layers.Next(BowUp, 0, casts));
            Assert.Equal(0u, Layers.Next(BowUp, BowUp, casts));
            Assert.Equal(BowUp, Layers.Next(BowUp, 77, casts));               // something of the game's came in between
            Assert.Equal(BowDown, Layers.Next(0, BowUp, casts));
            Assert.Equal(StaffDown, Layers.Next(0, StaffLeft, casts));
            Assert.Equal(0u, Layers.Next(0, BowDown, casts));
            Assert.Equal(0u, Layers.Next(0, 77, casts));                      // what the game does with somebody who doesn't aim is not ours
        }
    }

    // ------------------------------------------------------------------------------------------------------------ spells

    /// <summary>The game's own layers, with numbers as they have them, and a body that goes through what the mod does with it in every step.</summary>
    private sealed class Caster
    {
        private static readonly FrozenDictionary<string, uint> Names = SaddleAim.Draws.Keys.Select((n, i) => (n, Id: 100 + (uint)i)).ToFrozenDictionary(d => d.n, d => d.Id);
        private static readonly FrozenDictionary<uint, AimCast> Kinds = Names.ToFrozenDictionary(d => d.Value, d => SaddleAim.Draws[d.Key]);
        private readonly byte[] _body = new byte[64], _seen = new byte[5];
        internal uint Hold;
        internal bool Casts;
        internal AimCast Single;
        /// <summary>What the graph was sent, one after the other.</summary>
        internal List<uint> Shown { get; } = [];

        internal Caster Step(string? game = null, AimLayers? layers = null)
        {
            ref var body = ref _body[0];
            layers ??= Layers;
            if (game is not null) Places.Send(ref body, Names[game]);
            if (Places.Holds(ref body, Kinds)) Places.Replace(ref body, Kinds, layers, Hold);
            if (layers.Next(Hold, Places.LastLayer(ref body), Casts, Single) is not 0 and var layer) Places.Send(ref body, layer);
            for (var i = 0; i < 5; i++)
            {
                var slot = (_body[56] + i) % 5;
                if (_body[12 + 8 * slot] == _seen[slot]) continue;
                _seen[slot] = _body[12 + 8 * slot];
                Shown.Add(BitConverter.ToUInt32(_body, 8 + 8 * slot));
            }
            return this;
        }
    }

    [Theory]
    [InlineData("Staff_Cast_F_Reload", "Staff_Channel_F_Start", "Staff_Channel_F_Loop", "Staff_Channel_F_End", "saddle_aim_beam")]             // beams, bolts one after the other
    [InlineData("Staff_Cast_U_Reload", "Staff_Channel_U_Loop", "Staff_Channel_U_Loop", "Staff_Channel_U_End", "saddle_aim_high")]             // a shield, a healing light, a wisp
    [InlineData("Staff_Cast_U_Reload", "Staff_Channel_U_Start", "Staff_Channel_U_Loop", "Staff_Channel_U_End", "saddle_aim_high")]
    [InlineData("Staff_Cast_F_Reload", "Staff_Channel_Flame_Start", "Staff_Channel_Flame_Loop", "Staff_Channel_Flame_End", "saddle_aim_beam")]
    public void ASpellShowsForAsLongAsItLasts(string draw, string start, string loop, string end, string clips)
    {
        var (ahead, left) = clips.EndsWith("beam", StringComparison.Ordinal) ? (Beam, BeamLeft) : (Raised, RaisedLeft);
        var rider = new Caster { Hold = StaffUp, Casts = true };
        rider.Step(draw).Step().Step();
        Assert.Equal([StaffUp], rider.Shown);
        rider.Step(start).Step().Step();
        Assert.Equal([StaffUp, ahead], rider.Shown);
        rider.Step(loop).Step().Step(loop).Step();                            // it goes on and doesn't begin again
        Assert.Equal([StaffUp, ahead], rider.Shown);
        rider.Hold = StaffLeft;                                               // they turn while it lasts
        rider.Step().Step(loop).Step();
        Assert.Equal([StaffUp, ahead, left], rider.Shown);
        rider.Step(end).Step().Step();
        Assert.Equal([StaffUp, ahead, left, CastDown], rider.Shown);
        rider.Casts = false;                                                  // the spell is over, and they still aim
        rider.Step().Step();
        Assert.Equal([StaffUp, ahead, left, CastDown, StaffLeft], rider.Shown);
        rider.Hold = 0;
        rider.Step().Step();
        Assert.Equal([StaffUp, ahead, left, CastDown, StaffLeft, StaffDown], rider.Shown);
    }

    [Fact]
    public void ASpellThatIsBrokenOffLeavesNoArmInTheAir()
    {
        var rider = new Caster { Hold = StaffUp, Casts = true };
        rider.Step("Staff_Channel_F_Start").Step();
        rider.Casts = false;                                                  // hurt, or out of mana: the game sends no end
        rider.Step().Step();
        Assert.Equal([Beam, StaffUp], rider.Shown);
        rider.Casts = true;
        rider.Step("Staff_Channel_U_Loop").Step();
        (rider.Hold, rider.Casts) = (0, false);                               // they get off
        rider.Step().Step();
        Assert.Equal([Beam, StaffUp, Raised, CastDown], rider.Shown);
    }

    /// <summary>The game sends the layer of a beam once, as it begins. The horse rears, the arms go down for as long as that takes, and the spell goes on all the while.</summary>
    [Theory]
    [InlineData("Staff_Channel_F_Loop", "saddle_aim_beam_0_0", "saddle_aim_beam_l30_u35", SaddleAim.RestBeam)]
    [InlineData("Staff_Channel_U_Loop", "saddle_aim_high_0", "saddle_aim_high_l30", SaddleAim.RestHigh)]
    public void ASpellComesBackAsTheHorseStandsAgain(string loop, string ahead, string left, string rests)
    {
        var rider = new Caster { Hold = StaffUp, Casts = true };
        rider.Step(loop).Step();
        rider.Hold = 0;                                                       // it rears
        rider.Step().Step().Step(loop).Step();                                // and a layer of the game in the middle of it tells nobody anything new
        Assert.Equal([Ids[ahead], Ids[rests]], rider.Shown.Distinct());
        rider.Hold = StaffLeft;                                               // it stands
        rider.Step().Step();
        Assert.Equal(Ids[left], rider.Shown[^1]);
        Assert.Equal(1, rider.Shown.Count(s => s == Ids[left]));

        rider.Hold = 0;                                                       // once more, and this time the spell is over before it stands
        rider.Step().Step();
        Assert.Equal(Ids[rests], rider.Shown[^1]);
        rider.Casts = false;
        rider.Step().Step();
        Assert.Equal(CastDown, rider.Shown[^1]);
        (rider.Hold, rider.Casts) = (StaffUp, true);                          // the next one is only drawn
        rider.Step("Staff_Cast_F_Reload").Step();
        Assert.Equal(StaffUp, rider.Shown[^1]);
    }

    /// <summary>A quick cast: the spell is there before the body has gone over into its seat.</summary>
    [Fact]
    public void ASpellThatBeganBeforeTheSeatShowsOnceTheyAreInIt()
    {
        var rider = new Caster { Casts = true };
        rider.Step("Staff_Channel_F_Start").Step("Staff_Channel_F_Loop").Step();
        rider.Hold = StaffLeft;
        rider.Step().Step();
        Assert.Equal(BeamLeft, rider.Shown[^1]);
    }

    [Fact]
    public void ASingleSpellFromTheLayersIsRaisedUntilItIsOver()
    {
        var rider = new Caster { Hold = StaffUp, Casts = true };
        rider.Step("Staff_Cast_U_Reload").Step("Staff_Cast_U_Shoot").Step().Step("Staff_Cast_U_Reload").Step();       // the next one follows at once
        Assert.Equal([StaffUp, Raised, StaffUp], rider.Shown);
        rider.Step("Staff_Cast_U_Shoot");
        rider.Casts = false;
        rider.Step().Step();
        Assert.Equal([StaffUp, Raised, StaffUp, Raised, StaffUp], rider.Shown);
    }

    [Theory]
    [InlineData("Staff_Cast_F_Reload", "Attack_Fireball_Fast_FullBody", "saddle_aim_beam_0_0", "saddle_aim_beam_l30_u35")]          // bolts and balls
    [InlineData("Staff_Cast_F_Reload", "Attack_Fireball_FullBody", "saddle_aim_beam_0_0", "saddle_aim_beam_l30_u35")]               // acid, roots
    [InlineData("Staff_Cast_F_Reload", "Attack_Chain_Lightning_FullBody", "saddle_aim_beam_0_0", "saddle_aim_beam_l30_u35")]
    [InlineData("Staff_Cast_U_Reload", "Attack_Meteor_FullBody", "saddle_aim_high_0", "saddle_aim_high_l30")]                       // meteors, pillars, totems, a blizzard, a skeleton
    public void ASingleSpellIsMadeByTheStaffAlone(string draw, string move, string ahead, string left)
    {
        var rider = new Caster { Hold = StaffUp, Casts = true };
        rider.Step(draw).Step();
        rider.Single = SaddleAim.Singles[move];                               // the game's move plays now: it sends no layer with it
        rider.Step().Step();
        Assert.Equal([StaffUp, Ids[ahead]], rider.Shown);
        rider.Hold = StaffLeft;
        rider.Step().Step();
        rider.Single = AimCast.None;                                          // the key is still down: the next one is drawn
        rider.Step(draw).Step();
        Assert.Equal([StaffUp, Ids[ahead], Ids[left], StaffLeft], rider.Shown);
        rider.Single = SaddleAim.Singles[move];
        rider.Step();
        (rider.Single, rider.Casts, rider.Hold) = (AimCast.None, false, 0);
        rider.Step().Step();
        Assert.Equal([StaffUp, Ids[ahead], Ids[left], StaffLeft, Ids[left], CastDown], rider.Shown);
    }

    [Fact]
    public void ABowDoesWhatItDid()
    {
        var rider = new Caster { Hold = BowUp, Casts = true };
        foreach (var layer in SaddleAim.Draws.Keys.Where(n => n.StartsWith("Bow", StringComparison.Ordinal))) rider.Step(layer).Step();
        rider.Casts = false;
        rider.Step();
        Assert.All(rider.Shown, s => Assert.Equal(BowUp, s));
        Assert.All(AimSeat.AllHolds(AimArms.Bow), n => Assert.All(Enum.GetValues<AimCast>().Where(c => c != AimCast.Over), c => Assert.Equal(Ids[n], Layers.For(Ids[n], c))));
    }

    [Fact]
    public void EveryWayToHoldTheStaffHasItsSpells()
    {
        foreach (var a in AimSeat.AsideSteps)
            foreach (var u in AimSeat.UpSteps)
            {
                var hold = Ids[AimSeat.Hold(AimArms.Staff, a, u)];
                Assert.Equal((Ids[AimSeat.Beam(a, u)], Ids[AimSeat.Raised(a)], CastDown, hold), (Layers.For(hold, AimCast.Beam), Layers.For(hold, AimCast.Raised), Layers.For(hold, AimCast.Over), Layers.For(hold, AimCast.None)));
            }
        Assert.All(SaddleAim.Draws, d => Assert.Equal(d.Key.Contains("_End", StringComparison.Ordinal) ? AimCast.Over : d.Key.Contains("Reload", StringComparison.Ordinal) || !d.Key.StartsWith("Staff", StringComparison.Ordinal)
            ? AimCast.None : d.Key.Contains("_U_", StringComparison.Ordinal) ? AimCast.Raised : AimCast.Beam, d.Value));
    }

    /// <summary>A game whose graph has no room for them: a spell shows as the staff that is held up, as it did.</summary>
    [Fact]
    public void WithoutTheSpellsTheWeaponStaysUp()
    {
        var few = new AimLayers(Ids.Where(i => !i.Key.Contains("beam", StringComparison.Ordinal) && !i.Key.Contains("high", StringComparison.Ordinal) && i.Key != SaddleAim.LowerCast).ToFrozenDictionary());
        var rider = new Caster { Hold = StaffUp, Casts = true };
        foreach (var layer in new[] { "Staff_Cast_F_Reload", "Staff_Channel_F_Start", "Staff_Channel_F_Loop", "Staff_Channel_F_End" }) rider.Step(layer, few).Step(layers: few);
        Assert.All(rider.Shown, s => Assert.Equal(StaffUp, s));
        rider.Hold = 0;
        Assert.Equal(StaffDown, rider.Step(layers: few).Shown[^1]);
    }

    private static readonly AimPlaces Places = new(Action: 0, Plays: 0, Abilities: 0, Shown: 0, Restarts: 4, Events: 8, Event: 8, Counter: 4, Next: 56, Arms: 0, Bow: 1, Staff: 2, Wand: 3);

    [Fact]
    public void ADrawOfTheGameNeverReachesTheGraph()
    {
        var draws = new uint[] { 70, 71 }.ToFrozenDictionary(d => d, _ => AimCast.None);
        var body = new byte[64];
        Places.Send(ref body[0], 71);                                         // a shot on foot, long ago
        Places.Send(ref body[0], 50);                                         // something else the game does with a body
        Assert.True(Places.Holds(ref body[0], draws));
        Places.Replace(ref body[0], draws, Layers, BowUp);
        Assert.Equal((BowDown, 50u), (BitConverter.ToUInt32(body, 8), BitConverter.ToUInt32(body, 16)));
        Assert.Equal((1, 1), (body[12], body[20]));                           // nothing of that is news to the graph
        Assert.False(Places.Holds(ref body[0], draws));

        Places.Send(ref body[0], 70);
        Places.Replace(ref body[0], draws, Layers, BowUp);
        Assert.Equal(BowUp, Places.LastLayer(ref body[0]));
        Assert.Equal((2, 3), (body[28], body[56]));                           // in its own slot, and seen
    }

    [Fact]
    public void ASeatGoesOnAsThePoseComesBackUnderIt()
    {
        var (runs, rider) = (new SeatRuns(), new EntityId(5));
        uint? Keeps(EntityId who, uint seat, uint count) => runs.Step(who, seat, count, 0, keeps: true, swings: false).Count;
        Assert.Null(Keeps(rider, 10, 3));
        Assert.Null(Keeps(rider, 10, 3));
        Assert.Equal(3u, Keeps(rider, 10, 4));
        Assert.Equal(3u, Keeps(rider, 10, 4));                                // the same step once more
        Assert.Null(Keeps(rider, 11, 4));                                     // another seat begins at its beginning
        Assert.Equal(4u, Keeps(rider, 11, 5));
        Assert.Null(Keeps(rider, 0, 5));
        Assert.Null(Keeps(rider, 11, 5));
        Assert.Null(Keeps(new EntityId(6), 11, 9));
    }

    [Fact]
    public void ARidingClipWithNoSwingOverItBeginsWhenTheGameSaysSo()
    {
        var (runs, rider) = (new SeatRuns(), new EntityId(5));
        Assert.Equal((default(uint?), false, BlowBegins.No), runs.Step(rider, 1, 3, 0, false, false));
        Assert.Equal((null, false, BlowBegins.No), runs.Step(rider, 1, 4, 1, false, false));
        Assert.Equal((null, true, BlowBegins.No), runs.Step(rider, 1, 4, 2, false, true));
        Assert.Equal((4u, false, BlowBegins.No), runs.Step(rider, 1, 5, 3, false, false));   // but the end of a swing is no beginning
        Assert.Equal((null, false, BlowBegins.No), runs.Step(rider, 2, 5, 4, false, true));  // another one is named first, swing or not
        Assert.Equal((null, true, BlowBegins.No), runs.Step(rider, 2, 5, 4 + SeatRuns.Enters, false, true));
    }

    /// <summary>A swing leaves them in the state they are in, and what the game does with their whole body doesn't. A new beginning gets through after a swing if it is said that one is meant.</summary>
    [Fact]
    public void SinceWhenTheySitIsKnownAndABeginningThatIsMeantGetsThrough()
    {
        var (runs, rider) = (new SeatRuns(), new EntityId(5));
        Assert.Null(runs.Since(rider));
        runs.Step(rider, 1, 3, 10, false, false);
        runs.Step(rider, 1, 3, 11, false, true);
        Assert.Equal((3u, false, BlowBegins.No), runs.Step(rider, 1, 4, 12, false, false));
        Assert.Equal(10, runs.Since(rider));
        runs.Forget(rider);
        Assert.Null(runs.Since(rider));
        Assert.Equal((null, false, BlowBegins.No), runs.Step(rider, 1, 3, 13, false, false));
        Assert.Equal((null, false, BlowBegins.No), runs.Step(rider, 1, 4, 14, false, false));
        Assert.Equal(13, runs.Since(rider));
        runs.Step(rider, 0, 4, 15, false, false);
        Assert.Null(runs.Since(rider));
        runs.Step(rider, 1, 5, 16, false, false);
        Assert.Equal(16, runs.Since(rider));
    }

    // ------------------------------------------------------------------------------------------------------------ swings

    /// <summary>
    /// A rider with a wand, and as much of the player's graph as a swing meets, by its rules (StateMachine): the legs go into a state as its number is named
    /// and it isn't the one they are in, or with a new count; the arms' layer comes on as it is sent, and is let go of in the first picture in which the legs' number is on the list of those that want
    /// both arms. Kiln puts every state of ours on that list. A player's game draws more than one picture in a step.
    /// </summary>
    private sealed class Swinger
    {
        internal const uint Canter = 1, Gallop = 2, Rear = 3, Idle = 900, Swing = 901, Spell = 52;
        internal const double Lasts = 1.417 - 0.3, Sequence = 1.42;
        private static readonly AimPlaces Places = SaddleAimTests.Places with { Plays = 4 };
        private readonly AimGraph _graph = new(Places, Layers, new[] { Canter, Gallop, Rear }.ToFrozenSet(), Poses, FrozenDictionary<uint, AimCast>.Empty, Singles, Strikes.None);
        private readonly SeatRuns _runs = new();
        private readonly byte[] _actor = new byte[8], _body = new byte[64], _seen = new byte[5];
        private uint _count = 7;
        private double _now, _swung = double.NaN;
        internal AimTold Told = new(Canter, 0, 0);
        internal uint Action = Canter;
        internal bool Plays;
        internal uint Legs, LegsCount;
        internal int Begins, Whole, Cut;
        internal List<uint> Sent { get; } = [];

        internal Swinger Go(double seconds, bool swing = false)
        {
            for (var end = _now + seconds; _now < end - 1e-9; _now += Step, swing = false)
            {
                BitConverter.TryWriteBytes(_actor, Action);
                _actor[4] = (byte)(Plays || Action is Canter or Gallop or Rear ? 1 : 0);
                BitConverter.TryWriteBytes(_body, Action == 0 ? Idle : Action);                  // what the game's program chooses
                if (swing) Places.Send(ref _body[0], Swing);
                if (_graph.Step(_runs, new EntityId(5), Told, ref _actor[0], ref _body[0], _now) is { } change) _graph.Write(change, Told, ref _body[0]);
                for (var picture = 0; picture < 3; picture++) Draw();
            }
            return this;
        }

        /// <summary>One swing as the game plays it, and Kiln's pose back after it.</summary>
        internal Swinger Swings(uint action = 0, Action<Swinger>? middle = null)
        {
            (Action, Plays) = (action, true);
            Go(Sequence / 2, swing: true);
            middle?.Invoke(this);
            Go(Sequence / 2);
            (Action, Plays) = (Told.Pose, false);
            BitConverter.TryWriteBytes(_body.AsSpan(4), ++_count);
            return Go(2 * Step);
        }

        private void Draw()
        {
            var (id, count) = (BitConverter.ToUInt32(_body), BitConverter.ToUInt32(_body, 4));
            if (id is Canter or Gallop or Rear or Idle or Spell && (id != Legs || count != LegsCount)) (Legs, Begins) = (id, Begins + 1);
            LegsCount = count;
            if (!double.IsNaN(_swung) && _now - _swung >= Lasts) (_swung, Whole) = (double.NaN, Whole + 1);
            if (!double.IsNaN(_swung) && id is Canter or Gallop or Rear or Spell) (_swung, Cut) = (double.NaN, Cut + (double.IsNaN(_swung) ? 0 : 1));
            for (var i = 0; i < 5; i++)
            {
                var slot = (_body[56] + i) % 5;
                if (_body[12 + 8 * slot] == _seen[slot]) continue;
                _seen[slot] = _body[12 + 8 * slot];
                Sent.Add(BitConverter.ToUInt32(_body, 8 + 8 * slot));
                if (Sent[^1] == Swing) _swung = _now;
            }
        }
    }

    [Fact]
    public void AWandsSwingPlaysToItsEndOverTheRidingClip()
    {
        var rider = new Swinger().Go(1);
        Assert.Equal((Swinger.Canter, 1), (rider.Legs, rider.Begins));
        for (var i = 1; i <= 4; i++) Assert.Equal((i, 0), (rider.Swings().Whole, rider.Cut));                 // one after the other, as long as the key is down
        Assert.Equal((Swinger.Canter, 1), (rider.Legs, rider.Begins));                                        // and the legs never left their stride
    }

    [Fact]
    public void TheWandsOwnSpellLeavesThemInTheSaddleToo()
    {
        var rider = new Swinger().Go(1).Swings(Swinger.Spell);
        Assert.Equal((Swinger.Canter, 1, 1, 0), (rider.Legs, rider.Begins, rider.Whole, rider.Cut));
    }

    [Fact]
    public void ANewGaitComesAtOnceSwingOrNot()
    {
        var rider = new Swinger().Go(1).Swings(middle: r =>
        {
            r.Told = r.Told with { Pose = Swinger.Gallop };
            Assert.Equal(Swinger.Gallop, r.Go(Step).Legs);
        });
        Assert.Equal((Swinger.Gallop, 2, 1), (rider.Legs, rider.Begins, rider.Cut));                          // the arm comes down with it: the graph has no other way in
        Assert.Equal((1, 1), (rider.Swings().Whole, rider.Cut));
    }

    [Fact]
    public void ASwingGoesToTheSideTheyLookTo()
    {
        uint right = Ids["saddle_aim_turn_r60"], less = Ids["saddle_aim_turn_r30"];
        var rider = new Swinger { Told = new(Swinger.Canter, 0, 0, right, AimArms.Wand) };
        Assert.Empty(rider.Go(1).Sent);                                                                       // nobody turns before they swing
        rider.Swings();
        Assert.Equal([Swinger.Swing, right, BowDown], rider.Sent);
        rider.Swings(middle: r => r.Told = r.Told with { Turn = less });
        Assert.Equal([Swinger.Swing, right, less, BowDown], rider.Sent.Skip(3));
        rider.Told = rider.Told with { Turn = BowDown };                                                      // straight ahead
        rider.Swings().Swings();
        Assert.Equal(BowDown, rider.Sent[^1]);
        Assert.DoesNotContain(rider.Sent.Skip(7), l => l == right || l == less);
        Assert.Equal((4, 0), (rider.Whole, rider.Cut));
    }

    /// <summary>Whoever is on a horse that rears sits in a pose too, and that is no spell.</summary>
    [Fact]
    public void ASpellThatTheHorseBrokeOffStaysOver()
    {
        var graph = new AimGraph(Places with { Plays = 4 }, Layers, new[] { Swinger.Canter, Swinger.Rear }.ToFrozenSet(), Poses, FrozenDictionary<uint, AimCast>.Empty, Singles, Strikes.None);
        byte[] actor = [3, 0, 0, 0, 1, 0, 0, 0], body = new byte[64];
        Places.Send(ref body[0], Beam);
        Assert.False(graph.Step(new SeatRuns(), new EntityId(5), new AimTold(3, 0, 0), ref actor[0], ref body[0], 0)!.Value.Casts);
    }

    [Fact]
    public void TheGraphKnowsNothingOfTheNumberUnderASwing()
    {
        Assert.DoesNotContain(AimGraph.Unknown, RiderStates.All.Select(n => PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(SaddlePolicy.ModId, n))));
        Assert.DoesNotContain(AimGraph.Unknown, new[] { 0u, 0x4f93c537u });                                   // the game puts another in the place of these two
    }

    [Fact]
    public void ALayerIsSentAsTheGameSendsItsOwn()
    {
        var at = Places;
        var body = new byte[64];
        for (uint n = 1; n <= 12; n++)
        {
            at.Send(ref body[0], 100 + n);
            var slot = (int)((n - 1) % 5);
            Assert.Equal(100 + n, BitConverter.ToUInt32(body, 8 + 8 * slot));
            Assert.Equal((n - 1) / 5 + 1, body[12 + 8 * slot]);
            Assert.Equal(slot + 1, body[56]);
            Assert.Equal(100 + n, at.LastLayer(ref body[0]));
        }
    }

    // ------------------------------------------------------------------------------------------------------------ clips

    [Fact]
    public void EveryClipOfAnAimIsPacked()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "assets", "assets.json"))) root = Path.GetDirectoryName(root)!;
        using var pack = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "assets", "assets.json")));
        var packed = pack.RootElement.GetProperty("entries").EnumerateArray().Where(e => Path.GetFileName(e.GetProperty("file").GetString()!).StartsWith("clip_rider_saddle_aim", StringComparison.Ordinal))
            .ToDictionary(e => e.GetProperty("guid").GetString()!, e => e.GetProperty("file").GetString()!);
        var states = SaddleAim.States.ToArray();
        Assert.Equal(states.Length, states.Select(s => s.Name).Distinct().Count());
        Assert.Equal(packed.Keys.Order(StringComparer.Ordinal), states.Select(s => s.State.Clip).Distinct().Order(StringComparer.Ordinal));
        Assert.All(states.Where(s => s.Name is not (SaddleAim.LowerStaff or SaddleAim.LowerCast or SaddleAim.RestBeam or SaddleAim.RestHigh)), s => Assert.Equal($"clip_rider_{s.Name}.bin", Path.GetFileName(packed[s.State.Clip])));
        Assert.All(packed.Values, f => Assert.True(File.Exists(Path.Combine(root, "assets", f)), f));
        Assert.Equal(["saddle_aims_jump", "saddle_aims_land", "saddle_aims_land_run", "saddle_aims_land_run_off", "saddle_aims_leap", "saddle_aims_stop", "saddle_aims_stop_short"],
            states.Where(s => s.Name.StartsWith("saddle_aims", StringComparison.Ordinal) && s.State.Loop == false).Select(s => s.Name).Order(StringComparer.Ordinal));
    }

    /// <summary>The game drops a layer 0.3 s before its clip ends, a loop too, and misses the next one meanwhile: at full speed the arms came down again while the player
    /// still aimed, and the first hold after the lowered arms never came.</summary>
    [Fact]
    public void ALayerStaysOnForLongerThanAnybodyAims()
    {
        var layers = SaddleAim.States.Where(s => s.Name.StartsWith(AimSeat.Holds, StringComparison.Ordinal)).ToArray();
        Assert.Equal(3 * (AimSeat.AsideSteps.Length * AimSeat.UpSteps.Length + 1) + AimSeat.AsideSteps.Length + 2 + (AimSeat.AsideSteps.Length - 1), layers.Length);
        Assert.All(layers, h => Assert.True((LengthOf(h.State.Clip) - 0.3) / h.State.Speed > 120 && h.State.Loop == true, h.Name));
        Assert.All(SaddleAim.States.Except(layers), s => Assert.Null(s.State.Speed));                    // a seat keeps the horse's stride
    }

    /// <summary>One machine of the graph takes 34 ways in, and the game has some of its own in each: Kiln leaves out what comes after. One stays free for other mods in the fullest.</summary>
    [Theory]
    [InlineData(SaddleAim.BowLike, 4)]
    [InlineData(SaddleAim.StaffLike, 4)]
    [InlineData(SaddleAim.CastLike, 6)]
    [InlineData(SaddleFight.Like, 5)]
    public void EachMachineHasRoomForOurs(string like, int game) => Assert.InRange(SaddleAim.States.Concat(SaddleFight.States).Count(s => s.State.Like == like), 1, 34 - 1 - game);

    // Seconds, from the file itself: pictures by pictures a second.
    private static double LengthOf(string clip)
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "assets", "assets.json"))) root = Path.GetDirectoryName(root)!;
        using var pack = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "assets", "assets.json")));
        var file = pack.RootElement.GetProperty("entries").EnumerateArray().First(e => e.GetProperty("guid").GetString() == clip).GetProperty("file").GetString()!;
        var bytes = File.ReadAllBytes(Path.Combine(root, "assets", file));
        return BitConverter.ToUInt16(bytes, 0x26) / (double)BitConverter.ToUInt16(bytes, 0x24);
    }

    /// <summary>Kiln's handshake carries the first 128 states of all mods by name (PlayerGraphGate.Join), and the server drops one with more than 4096 bytes of them: in the fifth
    /// test build the clips' own names came to 4450, and no message of any mod reached the player. The other mods need room there too.</summary>
    [Fact]
    public void TheNamesOfOurStatesLeaveRoomInTheHandshake()
    {
        var names = RiderStates.All.Order(StringComparer.Ordinal).ToArray();
        Assert.True(names.Length > 128);
        Assert.Equal(names.Length, names.Distinct().Count());
        Assert.InRange(Encoding.UTF8.GetByteCount(string.Join(',', names.Take(128).Select(n => $"{SaddlePolicy.ModId}/{n}"))), 1, 2600);
        Assert.All(names, n => Assert.InRange(n.Length, 1, RiderStates.Longest));                  // whichever 128 they are
        Assert.Equal(names.Length, names.Select(n => PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(SaddlePolicy.ModId, n))).Distinct().Count());
    }

    [Fact]
    public void EveryRidingClipHasASeatOrNone()
    {
        string[] none = [RiderPose.Rear, RiderPose.Kick];
        Assert.Equal(RiderPose.Clips.Select(c => c.Name).Where(n => !n.StartsWith("saddle_up_", StringComparison.Ordinal) && !n.StartsWith("saddle_down_", StringComparison.Ordinal) && !AirLooks.IsSeat(n) && !RiderPose.Floats(n)).Order(StringComparer.Ordinal),
            AimSeat.Strides.Keys.Concat(AimSeat.Once).Concat(none).Order(StringComparer.Ordinal));
        Assert.All(AimSeat.Strides, s => Assert.Equal(HorseClips.StrideOf(LegsOf(s.Key))!.Value, s.Value, 6));

        static Legs LegsOf(string pose) => pose.Split('_')[1] switch { "walk" => Legs.Walk, "trot" => Legs.Trot, "canter" => Legs.Canter, _ => Legs.Gallop };
    }

    // ------------------------------------------------------------------------------------------------------------ watch

    private static readonly AimNow Up = new(true, true, AimArms.Bow, 0, 0, 7, 100), Down = Up with { Aims = false };

    private static string? Watch(IEnumerable<AimNow> steps, bool room = true)
    {
        var watch = new AimWatch();
        var said = steps.Select(s => watch.Step(Step, s, () => room)).Where(l => l is not null).ToArray();
        Assert.True(said.Length <= 1, string.Join("; ", said));
        return said.FirstOrDefault();
    }

    private static IEnumerable<AimNow> For(AimNow now, int steps = 60) => Enumerable.Repeat(now, steps);

    [Fact]
    public void AnAimThatEndsWithItsKeyIsNobodysBusiness()
    {
        Assert.Null(Watch([.. For(Up), .. For(default(AimNow) with { Health = 100 })]));
        Assert.Null(Watch([.. For(Down, 10), .. For(Up), .. For(Up with { Wants = false }), .. For(default)]));
        Assert.Null(Watch(For(Down with { Arms = AimArms.None })));           // a shield goes up on the same key
    }

    [Fact]
    public void AnAimCutShortSaysWhy()
    {
        Assert.Equal("ended early: the game ended it", Watch([.. For(Up), .. For(Down)]));
        Assert.Equal("ended early: no room to stand up here", Watch([.. For(Up), .. For(Down)], room: false));
        Assert.Equal("ended early: they took something else in hand", Watch([.. For(Up), .. For(Down with { Hand = 8, Arms = AimArms.None })]));
        Assert.Equal("ended early: they were hurt", Watch([.. For(Up), .. For(Up with { Health = 60 }, 5), .. For(Down with { Health = 60 })]));
        Assert.Equal("ended early: they died", Watch([.. For(Up), .. For(Down with { Health = 0 })]));
        Assert.Equal("didn't begin: the game gives no reason", Watch(For(Down)));
        Assert.Equal("didn't begin: no room to stand up here", Watch(For(Down), room: false));
        Assert.Null(Watch([.. For(Down, 30), .. For(Up)]));
    }

    [Fact]
    public void GettingOffWhileAimingIsSaidToo()
    {
        var watch = new AimWatch();
        watch.Step(Step, Up, () => true);
        Assert.Equal("ended early: they got off", watch.Ends("they got off"));
        Assert.Null(watch.Ends("the ride ended"));
    }
}
