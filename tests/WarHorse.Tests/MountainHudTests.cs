// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class MountainHudTests
{
    [Fact]
    public void TheServerEnablesTheRightKeysAndHeatIsSeparateFromBreath()
    {
        using var both = TwoMounts.Load();
        var rules = new HorseRules { HorsesTire = false };
        var heat = new HeatStore();
        heat.Warm(0.5 - heat.Share, "half");
        var hud = MountainHud.Of(rules, heat);
        Assert.Equal(125, hud.Heat);
        var message = new HorseHudMessage { Mode = HorseHudMode.Riding, Livery = "salamander-ember", Mountain = hud };
        var model = new HorseHudModel();
        model.Step(message, 0.2);
        Assert.Equal(0, model.WindRow);
        Assert.Equal(0.5, model.Heat.Fill);
        Assert.Equal(4, Enumerable.Range(0, 8).Sum(i => HorseHudPainter.Lit(model.Heat.Fill, i)));
        var moves = new MountMoveModel();
        moves.Hears(message, 0);
        Assert.Equal(["move/trail", "move/shield", "move/updraft", "move/bite"], moves.Row(0).Select(m => m.Key));
        for (var slot = 1; slot <= 4; slot++) Assert.Equal(slot, moves.Press(slot, 1)!.Slot);
        rules.HeatShield = false;
        moves.Hears(message with { Mountain = MountainHud.Of(rules, heat) }, 2);
        Assert.Null(moves.Press(2, 3));
        Assert.NotNull(moves.Press(3, 3));
        Assert.Null(moves.Press(1, HorseHudPanel.SilenceMs + 2));
        rules.StoredHeat = false;
        Assert.Equal(default, MountainHud.Of(rules, heat));
    }

    [Fact]
    public void AtAVentTheHeatMovesSayWhatTheyCost()
    {
        using var both = TwoMounts.Load();
        var mount = Mounts.Of("salamander-ember");
        var how = mount.Heat!;
        HorseRules rules = new();
        HeatStore store = new();
        store.Warm(1, "ready");
        store.Step(how, 1, moving: false, wet: false, vent: true);
        var hud = MountainHud.Of(rules, store);
        Assert.Equal(MountainCue.Vent, hud.Cue);
        Assert.Equal(("hud/vent", false), HorseHudModel.WordOf(new() { Mode = HorseHudMode.Riding, Mountain = hud }));
        var row = MountMoveModel.RowFor(mount, hud);
        Assert.Equal([how.Trail.Cost, how.Shield.Cost, how.Draft.Cost, 0], row.Select(move => move.Cost));
        Assert.DoesNotContain(row, move => move.Quiet);
        Assert.Equal([false, false, true, false], MountMoveModel.RowFor(mount, hud with { NearVent = false }).Select(move => move.Quiet));
        Assert.True(store.Lift(how.Draft, default, new(42), true, rules.RisingAir.Add));
        Assert.Equal(how.Draft.Strength, rules.RisingAir.LiftAt(default));
        hud = MountainHud.Of(rules, store);
        Assert.Equal(HorseHudMessage.Pack(1 - how.Draft.Cost), hud.Heat);
        Assert.Equal([false, true, true, false], MountMoveModel.RowFor(mount, hud).Select(move => move.Quiet));
        var pen = new WildHudTests.Pen();
        MountMovePanel.Paint(pen, [("T", "Updraft 65%", -1)]);
        Assert.Equal(["T", "Updraft 65%"], pen.All.Where(d => d.Kind == "words").Select(d => d.Words));
        rules.StoredHeat = false;
        Assert.Equal(4, Assert.Single(MountMoveModel.RowFor(mount, MountainHud.Of(rules, store))).Slot);
    }

    [Fact]
    public void TheStrikeIsPressedAndHeldAndReleasesWhenPerched()
    {
        using var both = TwoMounts.Load();
        var rules = new HorseRules();
        var hud = MountainHud.Of(rules, null, flying: true, catches: true, strikes: true);
        var moves = new MountMoveModel();
        var message = new HorseHudMessage { Mode = HorseHudMode.Riding, Livery = "gryphon-gold", Mountain = hud };
        moves.Hears(message with { Mountain = default }, 1);
        Assert.Equal(["move/talons", "move/beak"], moves.Row(1).Select(m => m.Key));
        Assert.Null(moves.Hold(slot => slot == 1, 1));
        moves.Hears(new MountMoveWait(1, 3), 2);
        moves.Hears(message, 5);
        Assert.True(moves.Left(1, 10) > 2.9);
        Assert.Equal("move/strike", Assert.Single(moves.Row(10)).Key);
        Assert.NotNull(moves.Press(1, 10));
        Assert.Equal(1, moves.Hold(slot => slot == 1, 11)!.Slot);
        Assert.Null(moves.Hold(slot => true, 12));
        var resting = MountainHud.Of(rules, null, true, true, true, perched: true);
        Assert.Equal(MountainCue.Spring, resting.Cue);
        moves.Hears(message with { Mountain = resting }, 13);
        Assert.Null(moves.Press(1, 14));
        Assert.Equal(0, moves.Hold(slot => true, 15)!.Slot);
        var climbing = MountainHud.Of(rules, null, true, true, true, catching: true);
        Assert.Equal(MountainCue.None, climbing.Cue);
        moves.Hears(message with { Mountain = climbing }, 16);
        Assert.Empty(moves.Row(16));
        Assert.Equal(MountainCue.PullOut, MountainHud.Of(rules, null, true, true, true, striking: true, pullOut: true).Cue);
        rules.DivingStrike = false;
        Assert.False(MountainHud.Of(rules, null, true, true, true).Has(MountainMoves.Strike));
    }

    [Fact]
    public void FlightTipsFadeAndThePulloutCueDoesNot()
    {
        Assert.True(MountainHints.Show(MountainCue.Brake, true, 1000));
        Assert.False(MountainHints.Show(MountainCue.Brake, true, 6000));
        Assert.True(MountainHints.Show(MountainCue.PullOut, false, 6000));
        Assert.False(MountainHints.Show(MountainCue.Spring, false, 0));
    }

    [Theory]
    [InlineData("salamander-ember")]
    [InlineData("gryphon-gold")]
    public void AGuideWithoutAThrowStillHearsTheRidersPreference(string coat)
    {
        using var both = TwoMounts.Load();
        List<bool> heard = [];
        var help = true;
        var panel = new WildHudPanel(null!, new(), _ => { }, taste => { heard.Add(taste.Answered); return true; }, () => help);
        var message = WildHudMessage.Of(new(default, coat, HorseGifts.Average, 0.7, true, true, null, 1, 0.6, Guide: new("wild/taken")));
        panel.Receive(message);
        help = false;
        panel.Step();
        Assert.Equal([true, false], heard);
        Assert.Equal(LeanSign.None, message.Sign);
        Assert.NotNull(message.Guide);
    }

    [Fact]
    public void MarksAndHeatSurvivePaddingAndNeverAppearOnOlderMessages()
    {
        WorldPosition lip = new(30.25, 200, -310);
        var hud = MountainHud.Of(new(), null, true, true, true, lip);
        Assert.Equal(MountainCue.Catch, hud.Cue);
        foreach (var extra in new[] { hud, new MountainHud(MountainMoves.Heat | MountainMoves.Burning, 201, MountainCue.Vent, NearVent: true), default })
        {
            var message = new HorseHudMessage { Mode = HorseHudMode.Riding, NeedFlags = 23, Mountain = extra };
            var writer = new NetWriter();
            message.Encode(writer);
            byte[] padded = [.. writer.ToArray(), 0, 0, 0];
            var reader = new NetReader(padded);
            Assert.Equal(message, HorseHudMessage.Decode(ref reader));
        }
        foreach (WildGuide? guide in new WildGuide?[] { new("wild/taken", lip, new(31, 20, 3)), new("wild/horse"), null })
        {
            var message = WildHudMessage.Of(new(default, "bay", HorseGifts.Average, 0.5, false, true, null, 0.8, 0.3, 17, Guide: guide));
            Assert.Equal(guide, message.Guide);
            var writer = new NetWriter();
            message.Encode(writer);
            byte[] padded = [.. writer.ToArray(), 0, 0, 0];
            var reader = new NetReader(padded);
            Assert.Equal(message, WildHudMessage.Decode(ref reader));
            Assert.Equal(17, message.Number);
        }
    }
}
