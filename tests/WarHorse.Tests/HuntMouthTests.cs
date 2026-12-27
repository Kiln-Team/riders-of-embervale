// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What she spits leaves her jaws, where they are in that clip at that moment. The places are measured in the models the game is built from (joint mouth_fire, from her root, to the right, up and ahead), in the size she has.</summary>
public sealed class HuntMouthTests
{
    private const float Made = DragonNumbers.MadeAt;

    [Fact]
    public void SheSpitsAheadOutOfHerJaws()
    {
        var found = Gobs(OnHerFeet, hunt => hunt.Mind.Blow == HuntBlow.Spit, 3);
        Assert.All(found, one => Near(new(0, 5.24f, 6.94f), one, 0.05f));
    }

    /// <summary>With her neck like a mast over her breast, and her head swinging a little to the left, the right and back.</summary>
    [Fact]
    public void HerFireRainLeavesHerJawsHighOverHerBreast()
    {
        Vector3[] from = [new(0, 7.72f, 4.86f), new(-0.47f, 7.71f, 4.85f), new(0.49f, 7.73f, 4.88f)];
        var found = Gobs(InHerFury, hunt => hunt.Mind.Blow == HuntBlow.Rains, 9);
        Assert.All(found, one => Assert.Contains(from, place => (one - place * Made).Length() < 0.05f));
        Assert.All(from, place => Assert.Contains(found, one => (one - place * Made).Length() < 0.05f));
    }

    /// <summary>Hanging in the air with her nose up her head goes down between her hands: they fall out of it, and not out of the air before her.</summary>
    [Fact]
    public void FromTheAirTheyFallOutOfHerJawsToo()
    {
        var found = Gobs(seed => HuntAirTests.Up(seed).Hunt, hunt => hunt.Mind.InTheAir == HuntUp.Hangs && Enumerable.Range(0, HuntNumbers.AirSpits).Any(i => hunt.Mind.Way!.In - i * HuntClips.SpitAir.Seconds - HuntClips.LetsGoAt is >= -0.001 and < 0.1), 9);
        Assert.All(found, one => Near(new(-0.08f, 0.93f, 5.15f), one, 0.35f));
    }

    private static void Near(Vector3 clip, Vector3 one, float within) => Assert.True((one - clip * Made).Length() < within, $"{one} for {clip * Made}");

    private static FakeHunt OnHerFeet(ulong seed) => HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, 6, 16), (FakeHunt.Bo, -9, 14), (FakeHunt.Cy, 14, 8));
    private static FakeHunt InHerFury(ulong seed)
    {
        var hunt = OnHerFeet(seed);
        HuntRotationTests.IsAt(hunt, 0.38);
        return hunt;
    }

    /// <summary>Where the gobs of that kind left her, in her own axes from her root as her body was then.</summary>
    private static List<Vector3> Gobs(Func<ulong, FakeHunt> begins, Func<FakeHunt, bool> which, int wanted)
    {
        List<Vector3> found = [];
        for (ulong seed = 1; seed <= 20 && found.Count < wanted; seed++)
        {
            var hunt = begins(seed);
            for (var end = hunt.Clock + 90; hunt.Clock < end && found.Count < wanted && hunt.Mind.Stage is HuntStage.Loose or HuntStage.Up;)
            {
                var (told, body) = (hunt.Signs.Count, hunt.Now!.Value);
                hunt.Step();
                foreach (var (_, sign) in hunt.Signs.Skip(told))
                {
                    if (sign.What != DragonDoes.Spit || sign.Phase != DragonPhase.Sign || !which(hunt)) continue;
                    Vector3 feet = new((float)(body.Feet.X - FakeHunt.Bait.X), (float)(body.Feet.Y - FakeHunt.Bait.Y), (float)(body.Feet.Z - FakeHunt.Bait.Z));
                    found.Add(Vector3.Transform(sign.At - sign.Way - feet, Quaternion.Conjugate(body.Attitude)));
                }
            }
        }
        Assert.True(found.Count >= wanted, $"only {found.Count}");
        return found;
    }
}
