// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

internal sealed partial class FakeHunt
{
    internal List<(EntityId Who, double Left)> Warnings { get; } = [];
    internal bool Connected { get; set; } = true;
    public bool CatchUp(EntityId who, double left)
    {
        if (!Connected) return false;
        Warnings.Add((who, left));
        return true;
    }
}

public sealed class HuntRageReviewTests
{
    private static FakeHunt Charging()
    {
        var (hunt, _) = HuntAirTests.Up(3, 2, 0.1);
        hunt.Until(h => h.Mind.Charged >= 0, 150);
        Assert.True(hunt.Mind.Charged >= 0);
        hunt.Moments.Clear();
        return hunt;
    }

    [Theory]
    [InlineData(0.1), InlineData(0.22), InlineData(0.25), InlineData(0.5)]
    public void TheWholeCourseKeepsOneDeadlineOnASlowServer(double step)
    {
        var hunt = Charging();
        var (began, ground) = (hunt.Clock, hunt.Feet.Y);
        hunt.Steps(step, DragonNumbers.MovesMost);
        hunt.Until(HuntStage.Loose, 80);
        var blow = Assert.Single(hunt.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now }).At;
        Assert.InRange(blow - began, RageCourse.Begins - step, RageCourse.Begins + step + 0.11);
        Assert.InRange(hunt.Flown.Where(f => f.At > began).Max(f => f.Feet.Y) - ground, 220, 250);
        Assert.Single(hunt.Moments, m => m == DragonMoment.TipsOver);
        Assert.Single(hunt.Moments, m => m == DragonMoment.HitsGround);
        var warning = Assert.Single(hunt.Signs, s => s.Sign is { What: DragonDoes.Climbs, Phase: DragonPhase.Sign });
        var hands = Assert.Single(hunt.Signs, s => s.Sign is { What: DragonDoes.Climbs, Phase: DragonPhase.Now });
        Assert.InRange(hands.At - warning.At - warning.Sign.Seconds, -0.01, step + 0.01);
        var (at, _, seconds) = Assert.Single(hunt.Sheltered);
        var first = hunt.Signs.First(s => s.Sign.What == DragonDoes.Charges);
        Assert.Equal(first.At + first.Sign.Seconds - RageCourse.Films, at, 4);
        Assert.InRange(at + seconds - blow, -RageCourse.Back + RageCourse.Spares - step, -RageCourse.Back + RageCourse.Spares + step);
        Assert.All(hunt.Signs.Where(s => s.Sign is { What: DragonDoes.Charges, Phase: not DragonPhase.Over } or { What: DragonDoes.Bomb, Phase: DragonPhase.Sign } or { What: DragonDoes.Tops, Phase: DragonPhase.Now }),
            s => Assert.InRange(s.At + s.Sign.Seconds - blow, -step - 0.01, step + 0.01));
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public void ChangingSpeedAtImpactCannotSkipOrRepeatTheBlow(bool faster)
    {
        var hunt = Charging();
        hunt.Steps(faster ? 0.22 : 0.1, DragonNumbers.MovesMost);
        hunt.Until(h => h.Mind.Way is { Part: HuntPart.Bombs, In: >= 0.85 } || h.Mind.High == HuntHigh.Struck, 40);
        hunt.Steps(faster ? 0.01 : 0.25, faster ? 0.01 : DragonNumbers.MovesMost);
        hunt.Until(HuntStage.Loose, 30);
        Assert.Single(hunt.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Single(hunt.Moments, m => m == DragonMoment.HitsGround);
        Assert.Equal(TuneStage.Finale, hunt.Mind.Tune(null).Stage);
    }

    [Fact]
    public void ANewBodyInTheShotIsShelteredOnlyUntilTheSameDeadline()
    {
        var hunt = Charging();
        hunt.Until(h => h.Sheltered.Count > 0, 20);
        var (at, _, seconds) = Assert.Single(hunt.Sheltered);
        hunt.Hunters.Clear();
        hunt.For(2);
        EntityId late = new(85);
        hunt.Put(late, Vector3.Zero);
        hunt.Step();
        var replacement = hunt.Sheltered.Last();
        Assert.Contains(late, replacement.Who);
        Assert.DoesNotContain(FakeHunt.Ada, replacement.Who);
        Assert.Equal(at + seconds, replacement.At + replacement.Seconds, 5);
        hunt.Mind.Lands(new(late, HuntBlow.Fire, 0.1) { Lingers = true });
        Assert.DoesNotContain(hunt.Harmed, h => h.Harm.Who == late);
        hunt.Until(h => h.Clock > at + seconds);
        hunt.Mind.Lands(new(late, HuntBlow.Fire, 0.1) { Lingers = true });
        Assert.Contains(hunt.Harmed, h => h.Harm.Who == late);
    }

    [Fact]
    public void WhenTheLastPlayerComesBackHerClockHasWaitedForThem()
    {
        var hunt = Charging();
        hunt.For(4);
        hunt.Hunters.Clear();
        hunt.Asleep = true;
        hunt.For(18);
        hunt.Put(FakeHunt.Ada, Vector3.Zero);
        hunt.Asleep = false;
        hunt.Step();
        var tune = hunt.Mind.Tune(null);
        Assert.Equal(TuneStage.Rage, tune.Stage);
        Assert.InRange(tune.Blow!.Value, 21, 23);
        hunt.Until(HuntStage.Loose, 45);
        Assert.Single(hunt.Sheltered);
        Assert.Single(hunt.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
    }

    [Fact]
    public void AnOrderToLandCannotTakeThePlaceOfHerCharge()
    {
        var (hunt, _) = HuntAirTests.Up(3, 2, 0.1);
        var did = hunt.Mind.Order(new(HuntBlow.None, HuntAct.Down), FakeHunt.Ada);
        hunt.Until(HuntStage.Loose, 150);
        Assert.Single(hunt.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Equal(HuntDo.NotYet, did);
    }

    [Fact]
    public void AnOrderWhileStuckCannotPutTheFloorBackAfterTheBlow()
    {
        var hunt = Charging();
        hunt.Health = 0.38;
        Assert.Equal(0, hunt.Hit(FakeHunt.Ada, 0.2));
        Assert.Equal(0.38, hunt.Health);
        hunt.Until(h => h.Mind.High == HuntHigh.Struck, 30);
        var did = hunt.Mind.Order(new(HuntBlow.None, HuntAct.Dive), FakeHunt.Ada);
        Assert.True(hunt.Hit(FakeHunt.Ada, 0.01) > 0);
        Assert.Equal(HuntDo.NotYet, did);
    }

    [Fact]
    public void TheBlowFindsWhoeverIsThereNowAndSparesWhoeverJustStoodUp()
    {
        var hunt = Charging();
        hunt.Until(h => h.Mind.Tune(null).Blow < 1.5, 30);
        var middle = hunt.Mind.Dives;
        hunt.Hunters.Clear();
        EntityId late = new(86);
        hunt.Put(late, middle);
        hunt.Put(FakeHunt.Ada, middle);
        hunt.Hunters[FakeHunt.Bo] = new(FakeHunt.Bo, "", middle) { Up = false };
        hunt.Hunters[FakeHunt.Cy] = new(FakeHunt.Cy, "", middle) { Up = false };
        hunt.Step();
        hunt.Hunters[FakeHunt.Cy] = hunt.Hunters[FakeHunt.Cy] with { Up = true };
        hunt.Until(h => h.Mind.High == HuntHigh.Struck, 3);
        var hits = hunt.Harmed.Where(h => h.Harm.Blow == HuntBlow.Bombs).Select(h => h.Harm.Who).ToArray();
        Assert.Equal(2, hits.Length);
        Assert.Contains(late, hits);
        Assert.Contains(FakeHunt.Ada, hits);
    }

    [Theory]
    [InlineData(3), InlineData(16), InlineData(21)]
    public void TheTimeLimitLetsOnlyAnIrrevocableFallFinish(double after)
    {
        var hunt = Charging().For(after);
        hunt.Hangs(HuntNumbers.LongestHunt);
        hunt.Until(h => h.Mind.Over, 70);
        Assert.Equal(HuntEnd.TooLong, hunt.Mind.End);
        Assert.Equal(after > 20 ? 1 : 0, hunt.Said(DragonDoes.Bomb).Count(p => p == DragonPhase.Now));
        Assert.Null(hunt.Mind.Tune(null).Blow);
    }

    [Fact]
    public void PassingThroughHerWingDuringTheFilmDoesNotCountAsAHit()
    {
        var hunt = Charging();
        hunt.Until(h => h.Mind.Tune(null).Blow < 6, 30);
        hunt.Harmed.Clear();
        var (at, _, seconds) = Assert.Single(hunt.Sheltered);
        for (var i = 0; i < 9; i++)
        {
            var wing = Vector3.Transform(DragonNumbers.Turns + 6 * Vector3.UnitX, hunt.Now!.Value.Attitude);
            hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { At = hunt.Feet + wing, Flies = true };
            hunt.Step();
        }
        var hit = Assert.Single(hunt.Harmed, h => h.Harm.Blow == HuntBlow.Rams && h.Harm.Who == FakeHunt.Ada);
        Assert.InRange(hit.At - (at + seconds), -1e-6, 0.11);
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public void HerHandsAlsoStrikeOnceWhenTheServerChangesSpeed(bool faster)
    {
        var hunt = Charging();
        hunt.Until(h => h.Mind.High == HuntHigh.Struck, 30);
        hunt.Steps(faster ? 0.22 : 0.1, DragonNumbers.MovesMost);
        hunt.Until(h => faster ? h.Mind.Way!.Bursting >= HuntClips.OutStrikes + 0.34 : h.Said(DragonDoes.Climbs).Contains(DragonPhase.Now), 20);
        hunt.Steps(faster ? 0.01 : 0.25, faster ? 0.01 : DragonNumbers.MovesMost);
        hunt.Until(HuntStage.Loose, 10);
        Assert.Single(hunt.Signs, s => s.Sign is { What: DragonDoes.Climbs, Phase: DragonPhase.Now });
    }

    [Fact]
    public void TheLastPlayersReplacementGetsThePlaceOnceTheirConnectionIsReady()
    {
        var hunt = Charging();
        hunt.Hunters.Clear();
        hunt.Until(h => h.Said(DragonDoes.Bomb).Contains(DragonPhase.Sign), 27);
        hunt.Asleep = true;
        hunt.For(18);
        EntityId late = new(85);
        hunt.Put(late, hunt.Mind.Dives);
        hunt.Connected = false;
        hunt.Asleep = false;
        hunt.For(1);
        hunt.Connected = true;
        hunt.Until(h => h.Mind.High == HuntHigh.Struck, 8);
        var arrival = Assert.Single(hunt.Warnings, w => w.Who == late);
        Assert.InRange(arrival.Left, 5, 6);
        Assert.Single(hunt.Harmed, h => h.Harm.Who == late && h.Harm.Blow == HuntBlow.Bombs);
    }

    [Theory]
    [InlineData(0.1), InlineData(0.5)]
    public void EvenWhenSheCannotDigSheCannotBeShotIntoASecondCharge(double step)
    {
        var (hunt, _) = HuntAirTests.Up(3, 2, 0.1, new() { Land = static _ => OwnLand.Spared });
        hunt.Until(h => h.Mind.InTheAir == HuntUp.Lands, 150);
        hunt.Steps(step, DragonNumbers.MovesMost);
        hunt.Until(h => h.Mind.InTheAir == HuntUp.Soars, 60);
        Assert.True(hunt.Hit(FakeHunt.Ada, 1) > 0);
        hunt.Until(HuntStage.Loose, 100);
        Assert.Single(hunt.Signs, s => s.Sign is { What: DragonDoes.Charges, Phase: DragonPhase.Now });
        Assert.Equal(HuntStage.Loose, hunt.Mind.Stage);
        Assert.True(hunt.Hit(FakeHunt.Ada, 0.01) > 0);
        Assert.Equal(TuneStage.Finale, hunt.Mind.Tune(null).Stage);
    }
}
