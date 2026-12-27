// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the music is told of a real fight at a trap: each stage in its order, and the second in which her dive strikes. The scene of her end is in <see cref="HuntsTests"/>, the ride on her in
/// <see cref="DragonRidesTests"/>, the pegasus in <see cref="SkyHerdTests"/>.</summary>
public sealed class TuneStagesTests
{
    [Theory]
    [InlineData(1UL, 1 / 30.0), InlineData(2UL, 1 / 30.0), InlineData(3UL, 0.05), InlineData(4UL, 0.12)]
    public void AWholeFightIsToldInItsOrderAndTheDiveIsCountedDownToHerBlow(ulong seed, double step)
    {
        var hunt = new FakeHunt(seed: seed, step: step, clearing: true, land: new FakeEarth());
        List<(double At, TuneNow Now)> told = [];
        FakeHunt Until(Func<FakeHunt, bool> there, double most) => hunt.Until(h =>
        {
            if (told.Count == 0 || told[^1].At < h.Clock) told.Add((h.Clock, h.Mind.Tune(null)));
            return there(h);
        }, most);

        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        Until(h => h.Mind.Stage == HuntStage.Eats, 200).Mind.KnotHit(FakeHunt.Ada);
        Until(h => h.Mind.Stage == HuntStage.Loose, 200);
        hunt.Hunters.Clear();
        foreach (var (who, right, ahead) in ((EntityId, float, float)[])[(FakeHunt.Ada, 8, 14), (FakeHunt.Bo, -10, 12), (FakeHunt.Cy, 12, -6)]) hunt.Put(who, hunt.Beside(right, ahead));
        foreach (var up in HuntNumbers.UpAt)
        {
            hunt.Health = up - 0.001;
            Until(h => h.Mind.Stage == HuntStage.Up, 60);
            Until(h => h.Mind.Stage == HuntStage.Loose, 150);
        }
        var struck = hunt.Signs.Last(s => s.Sign.What == DragonDoes.Bomb && s.Sign.Phase == DragonPhase.Now).At;
        var end = hunt.Clock + 10;
        Until(h => h.Clock >= end, 20);
        hunt.Health = 0.26;
        Until(h => h.Mind.Blow == HuntBlow.None && h.Mind.Way!.IsOnHerFeet, 20);
        hunt.Hit(FakeHunt.Ada, 0.05);
        Until(h => h.Mind.Stage == HuntStage.Dazed, 20);
        end = hunt.Clock + 5;
        Until(h => h.Clock >= end, 20);

        List<TuneStage> stages = [];
        foreach (var (_, now) in told)
            if (stages.Count == 0 || stages[^1] != now.Stage) stages.Add(now.Stage);
        Assert.Equal([TuneStage.Lure, TuneStage.Ground, TuneStage.Air, TuneStage.Again, TuneStage.Air, TuneStage.Rage, TuneStage.Red, TuneStage.Finale, TuneStage.Held], stages);

        // The piece in which she charges herself up and the one of her dive are as long as she takes for it, to the beat.
        var (rage, red) = (told.Where(t => t.Now.Stage == TuneStage.Rage).ToArray(), told.Where(t => t.Now.Stage == TuneStage.Red).ToArray());
        var (score, off) = (Score.Load(), 2 * step + 0.05);
        Assert.InRange(struck - red[0].At, score.Find("dive")!.Length - off, score.Find("dive")!.Length + off);
        Assert.InRange(red[0].At - rage[0].At, score.Find("rage")!.Length - off, score.Find("rage")!.Length + off);
        Assert.All(rage.Concat(red), t => Assert.InRange(t.At + t.Now.Blow!.Value - struck, -off, off));
        Assert.InRange(told.First(t => t.Now.Stage == TuneStage.Finale).At - struck, -0.001, step + 0.001);
        Assert.Contains(told, t => t.Now is { Stage: TuneStage.Air } && t.Now.Mood!.Value.Is.HasFlag(TuneIs.Strips));
        Assert.Contains(told, t => t.Now is { Stage: TuneStage.Air } && !t.Now.Mood!.Value.Is.HasFlag(TuneIs.Strips));
        Assert.All(told, t => Assert.InRange(t.Now.Mood!.Value.Health, 0, 1));
    }

    [Fact]
    public void WhenSheLeavesItIsToldToTheEnd()
    {
        var hunt = new FakeHunt();
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        List<TuneStage> stages = [];
        // Nobody ever strikes the net's knot: she eats, and flies off.
        hunt.Until(h =>
        {
            var now = h.Mind.Tune(null).Stage;
            if (stages.Count == 0 || stages[^1] != now) stages.Add(now);
            return false;
        }, 400);
        Assert.True(hunt.Mind.Over);
        Assert.Equal([TuneStage.Lure, TuneStage.Leaves], stages);
        Assert.Equal(TuneStage.Leaves, hunt.Mind.Tune(null).Stage);
    }
}
