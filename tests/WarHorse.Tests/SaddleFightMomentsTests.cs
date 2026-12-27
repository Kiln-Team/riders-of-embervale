// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Three times have to meet: when the game counts the hits of an attack, when the swing we show for it has its blade there, and when the box of the blow is led there (<see cref="BlowReach.Passes"/>).</summary>
public sealed class SaddleFightMomentsTests
{
    private const string Sword = "SM_Attack_Sword_Shield_FullBody/Attack_", Long = "SM_Attack_Hammer_FullBody/Attack_", Great = "SM_Attack_Greatsword_FullBody/Attack_", Pair = "SM_Attack_Dual_Daggers_FullBody/Attack_";
    private const double Step = 1 / 24.0;

    /// <summary>Out of the game's files (server 27410843): the move an attack shows, what is in hand, from when it counts its hits and for how long, and half of its box.</summary>
    private static readonly (string Move, AimArms Arms, double From, double Lasts, Vector3 Half)[] Attacks =
    [
        (Sword + "Sword_Shield_01", AimArms.Blade, .217, .15, new(.2f, .55f, .2f)), (Sword + "Sword_Shield_02", AimArms.Blade, .217, .183, new(.2f, .55f, .2f)), (Sword + "Sword_Shield_03", AimArms.Blade, .367, .15, new(.2f, .55f, .2f)),
        (Sword + "Heavy", AimArms.Blade, .983, .117, new(.4f, .5f, .6f)),
        (Long + "Axe_01", AimArms.Long, .317, .233, new(.2f, .75f, .3f)), (Long + "Axe_02", AimArms.Long, .383, .267, new(.2f, .75f, .3f)), (Long + "Axe_03", AimArms.Long, .417, .267, new(.4f, .75f, .4f)),
        (Long + "Hammer_OverHead_01", AimArms.Long, .533, .267, new(.4f, .75f, .4f)), (Long + "Hammer_OverHead_02", AimArms.Long, .75, .267, new(.4f, .75f, .4f)),
        (Long + "Hammer_Whirl_01", AimArms.Long, .233, .267, new(.2f, .75f, .3f)), (Long + "Hammer_Whirl_03", AimArms.Long, .233, .167, new(.2f, .75f, .3f)),
        (Long + "Heavy_01", AimArms.Long, 1.133, .15, new(.4f, .8f, .8f)), (Long + "Heavy_02", AimArms.Long, .517, .183, new(.4f, .8f, .8f)),
        (Great + "Greatsword_01", AimArms.Long, .35, .267, new(.4f, .75f, .4f)), (Great + "Greatsword_02", AimArms.Long, .4, .267, new(.4f, .75f, .4f)), (Great + "Greatsword_03", AimArms.Long, .35, .25, new(.4f, .75f, .4f)),
        (Great + "Greatsword_05", AimArms.Long, .3, .3, new(.4f, .75f, .4f)), (Great + "Greatsword_02_OLD", AimArms.Long, .533, .267, new(.4f, .75f, .4f)), (Great + "Greatsword_Heavy", AimArms.Long, 1.05, .117, new(.5f, 1.2f, .5f)),
        (Pair + "Dual_Daggers_01", AimArms.Pair, .117, .167, new(.1f, .4f, .3f)), (Pair + "Dual_Daggers_02", AimArms.Pair, .117, .2, new(.1f, .4f, .3f)), (Pair + "Dual_Daggers_03", AimArms.Pair, .117, .3, new(.25f, .6f, .15f)),
        (Pair + "Dual_Daggers_04", AimArms.Pair, .117, .133, new(.25f, .6f, .15f)), (Pair + "Dual_Daggers_05", AimArms.Pair, .533, .233, new(.1f, .7f, .1f)), (Pair + "Heavy", AimArms.Pair, .733, .15, new(.3f, .7f, .2f)),
    ];

    /// <summary>When the blade of a clip, as it is drawn, gets into a man who stands close to the horse on the side it strikes at (measured on the solved poses).</summary>
    private static readonly Dictionary<string, double> Touches = new()
    {
        ["right"] = .25, ["left"] = .25, ["back_right"] = .32, ["back_left"] = .35, ["down_right"] = .48, ["right_both"] = .38, ["left_both"] = .42, ["back_both_right"] = .42, ["back_both_left"] = .42,
        ["down_both_right"] = .58, ["down_both_left"] = .58, ["heavy_right"] = 1.08, ["heavy_both_right"] = 1.22, ["heavy_both_left"] = 1.08,
    };

    public static TheoryData<string> Moves() => [.. Attacks.Select(a => a.Move)];

    /// <summary>The game counts in steps, and a rider can press the key in the middle of one.</summary>
    [Theory, MemberData(nameof(Moves))]
    public void TheBoxIsThereForTwoStepsOfTheGamesOwnTime(string move)
    {
        var (_, arms, from, lasts, _) = Attacks.Single(a => a.Move == move);
        foreach (var side in Enum.GetValues<BlowSide>())
        {
            var swing = SaddleFight.Of(move, arms, side).Layer!;
            var passes = SaddleFight.Passes(swing)!.Value;
            Assert.True(from + lasts - Math.Max(from, passes.From) >= 2 * Step - 1e-3, $"{side}: {swing} passes from {passes.From:f3} on, and the game counts from {from:f3} to {from + lasts:f3}");
        }
    }

    /// <summary>Whoever stands there is hit as the blade gets to them: not much before it is seen, never after it.</summary>
    [Fact]
    public void NobodyIsHitLongBeforeTheBladeIsSeenThere() => Assert.All(Touches, t =>
    {
        var early = t.Value - BlowReach.Passes[t.Key].From;
        // The heavy one for both hands serves for the second blow from overhead too, which the game counts sooner; for the heavy blows themselves the game's own time begins later.
        Assert.InRange(early, -.01, t.Key.StartsWith("heavy_both", StringComparison.Ordinal) ? .34 : .12);
    });

    /// <summary>Right on the way they look, close to the horse and a metre off it, whatever the attack and whatever the side.</summary>
    [Theory, MemberData(nameof(Moves))]
    public void WhoeverTheyLookAtIsInTheBox(string move)
    {
        var (_, arms, from, lasts, half) = Attacks.Single(a => a.Move == move);
        var box = new BlowBox(new(0, .7f, 0), Quaternion.Identity, half);
        // A box too long for a blade stays with the hand (BlowReachTests).
        if (BlowReach.At(MountBody.Horse, box, 90, .5) is null) return;
        foreach (var look in (int[])[-90, -60, 0, 60, 90])
            foreach (var late in (double[])[0, .5])
            {
                var side = SaddleFight.SideOf(look);
                var passes = SaddleFight.Passes(SaddleFight.Of(move, arms, side).Layer!)!.Value;
                var way = BlowReach.Way(look, side);
                foreach (var off in (double[])[.6, 1])
                {
                    var (sin, cos) = Math.SinCos(way * Math.PI / 180);
                    var far = 0.0;
                    while (BlowReach.From(MountBody.Horse, far * sin, far * cos) < off) far += .01;
                    var nearest = 99.0;
                    var first = Math.Max(0, Math.Ceiling((passes.From - from) / Step - late)) + late;               // the step in which it is led for the first time
                    for (var t = from + late * Step; t <= from + lasts; t += Step)
                    {
                        if (BlowReach.Across(t, passes.From, passes.To, from + first * Step) is not { } across || BlowReach.At(MountBody.Horse, box, way, across) is not { } at) continue;
                        var turn = Quaternion.Normalize(at.Turn * box.Turn);
                        var to = Vector3.Transform(new Vector3((float)(far * sin), (float)(.88 - MountBody.Horse.SeatHeight), (float)(far * cos)) - (at.Place + Vector3.Transform(box.Offset, at.Turn)), Quaternion.Inverse(turn));
                        nearest = Math.Min(nearest, new Vector3(Math.Max(0, Math.Abs(to.X) - half.X), Math.Max(0, Math.Abs(to.Y) - half.Y), Math.Max(0, Math.Abs(to.Z) - half.Z)).Length());
                    }
                    Assert.True(nearest < .6, $"look {look}, {off} m off, {late} of a step late: {nearest - .6:f2} m beside a man");
                }
            }
    }
}
