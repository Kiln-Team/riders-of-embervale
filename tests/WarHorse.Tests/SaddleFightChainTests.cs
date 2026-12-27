// SPDX-License-Identifier: MIT
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// The game's own chains, as its files have them: which blow lets which one begin, and how soon.
/// </summary>
public sealed class SaddleFightChainTests
{
    private const string Sword = "SM_Attack_Sword_Shield_FullBody/Attack_", Long = "SM_Attack_Hammer_FullBody/Attack_", Great = "SM_Attack_Greatsword_FullBody/Attack_",
        Pair = "SM_Attack_Dual_Daggers_FullBody/Attack_", Leap = "SM_Jump_Attack_FullBody/Jump_Attack_End_FullBody", Fists = "SM_Melee_Attack_FullBody/Attack_Unarmed_FullBody";

    /// <summary>One blow, the next, and the seconds from the start of the one to the start of the other, at the soonest (with the skill that quickens a chain).</summary>
    private static readonly (string From, string To, double After)[] Ways =
    [
        // One hand: sword, axe, mace, club, torch.
        (Sword + "Sword_Shield_01", Sword + "Sword_Shield_02", .45), (Sword + "Sword_Shield_02", Sword + "Sword_Shield_03", .45), (Sword + "Sword_Shield_03", Sword + "Sword_Shield_01", .76),
        (Sword + "Sword_Shield_01", Sword + "Heavy", .45), (Sword + "Sword_Shield_02", Sword + "Heavy", .45), (Sword + "Sword_Shield_03", Sword + "Heavy", .76), (Sword + "Heavy", Sword + "Heavy", 2.183),
        (Sword + "Jump_Uppercut", Leap, 1.1),
        // Great axe and hammer. The second row is a key pressed late.
        (Long + "Axe_01", Long + "Axe_02", .6), (Long + "Axe_02", Long + "Axe_03", .95), (Long + "Axe_03", Long + "Axe_01", 1.033), (Long + "Axe_03", Long + "Skill_Whirlwind_Hammer", 1.033),
        (Long + "Axe_01", Long + "Hammer_OverHead_01", .85), (Long + "Axe_02", Long + "Hammer_OverHead_01", 1.15), (Long + "Axe_03", Long + "Hammer_OverHead_01", 1.25),
        (Long + "Hammer_OverHead_01", Long + "Axe_01", .9), (Long + "Hammer_OverHead_01", Long + "Hammer_OverHead_02", 1.1),
        (Long + "Hammer_OverHead_02", Long + "Axe_01", 1.0), (Long + "Hammer_OverHead_02", Long + "Hammer_OverHead_01", 1.2),
        (Long + "Axe_01", Long + "Heavy_01", .7), (Long + "Axe_02", Long + "Heavy_01", .95), (Long + "Axe_03", Long + "Heavy_01", 1.033),
        (Long + "Hammer_OverHead_01", Long + "Heavy_01", .9), (Long + "Hammer_OverHead_02", Long + "Heavy_01", 1.0), (Long + "Heavy_01", Long + "Heavy_02", 2.21), (Long + "Heavy_02", Long + "Heavy_01", 1.466),
        (Long + "Jump_Uppercut", Leap, 1.0),
        // Wood axe and pickaxe.
        (Long + "Hammer_Whirl_01", Long + "Hammer_Whirl_03", .6), (Long + "Hammer_Whirl_03", Long + "Hammer_Whirl_01", .7),
        // Great sword.
        (Great + "Greatsword_01", Great + "Greatsword_02", .716), (Great + "Greatsword_02", Great + "Greatsword_03", .816), (Great + "Greatsword_03", Great + "Greatsword_01", 1.116), (Great + "Greatsword_03", Great + "Greatsword_04", 1.116),
        (Great + "Greatsword_01", Great + "Greatsword_05", .85), (Great + "Greatsword_02", Great + "Greatsword_05", 1.1), (Great + "Greatsword_03", Great + "Greatsword_05", 1.5),
        (Great + "Greatsword_05", Great + "Greatsword_03", .9), (Great + "Greatsword_05", Great + "Greatsword_02_OLD", 1.233),
        (Great + "Greatsword_02_OLD", Great + "Greatsword_01", 1.0), (Great + "Greatsword_02_OLD", Great + "Greatsword_04", 1.0), (Great + "Greatsword_02_OLD", Great + "Greatsword_05", 1.1),
        (Great + "Greatsword_01", Great + "Greatsword_Heavy", .716), (Great + "Greatsword_02", Great + "Greatsword_Heavy", .833), (Great + "Greatsword_03", Great + "Greatsword_Heavy", 1.116),
        (Great + "Greatsword_05", Great + "Greatsword_Heavy", .9), (Great + "Greatsword_Heavy", Great + "Greatsword_Heavy", 2.416), (Great + "Jump_Uppercut", Leap, 1.1),
        // Daggers.
        (Pair + "Dual_Daggers_01", Pair + "Dual_Daggers_02", .4), (Pair + "Dual_Daggers_02", Pair + "Dual_Daggers_03", .4), (Pair + "Dual_Daggers_03", Pair + "Dual_Daggers_04", .4), (Pair + "Dual_Daggers_04", Pair + "Dual_Daggers_01", .4),
        (Pair + "Dual_Daggers_01", Pair + "Dual_Daggers_05", .45), (Pair + "Dual_Daggers_02", Pair + "Dual_Daggers_05", .45), (Pair + "Dual_Daggers_03", Pair + "Dual_Daggers_05", .45), (Pair + "Dual_Daggers_04", Pair + "Dual_Daggers_05", .45),
        (Pair + "Dual_Daggers_01", Pair + "Heavy", .4), (Pair + "Dual_Daggers_02", Pair + "Heavy", .4), (Pair + "Dual_Daggers_03", Pair + "Heavy", .4), (Pair + "Dual_Daggers_04", Pair + "Heavy", .4),
        (Pair + "Heavy", Pair + "Dual_Daggers_01", 1.683), (Pair + "Heavy", Pair + "Heavy", 2.166), (Pair + "Jump_Uppercut", Leap, 1.0),
        (Fists, Fists, .4),
    ];

    internal static AimArms[] Hands(string from) => from switch
    {
        _ when from.StartsWith(Sword, StringComparison.Ordinal) => [AimArms.Blade, AimArms.Shield],
        _ when from.StartsWith(Pair, StringComparison.Ordinal) => [AimArms.Pair],
        Fists => [AimArms.None],
        _ => [AimArms.Long],
    };

    public static TheoryData<string, string, double> Chains()
    {
        var all = new TheoryData<string, string, double>();
        foreach (var (from, to, after) in Ways) all.Add(from, to, after);
        return all;
    }

    /// <summary>The only blows after which the same swing comes once more, and why. Each of them is seen all the same: <see cref="SaddleFight.Between"/>.</summary>
    private static readonly Dictionary<(string From, string To), string> Repeats = new()
    {
        [(Fists, Fists)] = "the game has one attack for every blow of a fist, so the swing can't know which one it is",
        [(Long + "Hammer_OverHead_02", Long + "Heavy_01")] = "the second blow of the hammer from overhead is as heavy as the heavy one, and lands when that swing does",
        [(Sword + "Heavy", Sword + "Heavy")] = "a heavy blow has one attack; the first one is over by then",
        [(Great + "Greatsword_Heavy", Great + "Greatsword_Heavy")] = "a heavy blow has one attack; the first one is over by then",
        [(Pair + "Heavy", Pair + "Heavy")] = "a heavy blow has one attack; the first one is over by then",
    };

    /// <summary>There and back looks better than there twice: on each side the next blow is another swing. Whoever wants the same one twice names the two in <see cref="Repeats"/>.</summary>
    [Theory, MemberData(nameof(Chains))]
    public void TwoBlowsInARowAreNeverTheSameSwing(string from, string to, double after)
    {
        var same = new List<string>();
        foreach (var arms in Hands(from))
            foreach (var side in Enum.GetValues<BlowSide>())
            {
                var (one, next) = (SaddleFight.Of(from, arms, side), SaddleFight.Of(to, arms, side));
                if (one.Layer is not null && one.Layer == next.Layer) same.Add($"{arms}, {side}: {one.Layer} plays for {one.Lasts:0.00} s and is asked for again after {after:0.00} s");
            }
        // One that isn't the same any more goes out of the list.
        if (Repeats.TryGetValue((from, to), out var why)) Assert.True(same.Count > 0, $"no longer the same swing: {why}");
        else Assert.True(same.Count == 0, string.Join("\n", same));
        if (why?.EndsWith("over by then", StringComparison.Ordinal) == true) Assert.All(Enum.GetValues<BlowSide>(), s => Assert.True(SaddleFight.Of(from, Hands(from)[0], s).Lasts <= after));
    }

    /// <summary>A pair that is no chain of the game's would never be looked at.</summary>
    [Fact]
    public void EveryRepeatIsOneOfTheChains() => Assert.All(Repeats.Keys, r => Assert.Contains(Ways, w => (w.From, w.To) == r));

    private static readonly Dictionary<string, uint> Ids = SaddleFight.States.Select(s => s.Name).Concat([SaddleAim.Lower, SaddleAim.LowerStaff, SaddleAim.LowerCast]).Select((n, i) => (n, i)).ToDictionary(x => x.n, x => (uint)(1000 + x.i));
    private static readonly string[] Names = [.. SaddleFight.Attacks.Keys];
    private static uint Number(string attack) => (uint)(1 + Array.IndexOf(Names, attack));
    private static readonly Strikes Blows = new(Ids, a => [Number(a)]);

    /// <summary>The graph doesn't begin a swing that is still playing. So either the next blow is another swing, or one step of another one comes before it and then its own, with the mark that says it has begun.</summary>
    [Theory, MemberData(nameof(Chains))]
    public void EveryBlowOfAChainIsSeen(string from, string to, double after)
    {
        var looked = 0;
        foreach (var arms in Hands(from))
            foreach (var side in Enum.GetValues<BlowSide>())
            {
                if (Blows.Of(Number(from), arms) is not { } one || Blows.Of(Number(to), arms) is not { } next || one.Layer(side, 0) is not { Layer: not 0 } first || next.Layer(side, 0).Layer == 0) continue;
                looked++;
                var (mark, sent) = next.Layer(side, first.Layer);
                Assert.True(sent != first.Layer, $"{arms}, {side}: the same swing again after {after:0.00} s, and nothing between");
                if (sent == next.Layer(side, 0).Layer) { Assert.NotEqual(0u, mark); continue; }
                Assert.Equal(0u, mark);
                Assert.Equal(next.Layer(side, 0), next.Layer(side, sent));
                Assert.NotEqual(0u, next.Layer(side, sent).Mark);
            }
        Assert.True(looked > 0 || SaddleFight.Of(from, Hands(from)[0]).Layer is null || SaddleFight.Of(to, Hands(from)[0]).Layer is null);
    }

    /// <summary>A wrong name in the list above would make its row say nothing.</summary>
    [Fact]
    public void EveryBlowOfTheChainsIsOneWeKnow() =>
        Assert.All(Ways, w => { Assert.Contains(w.From, SaddleFight.Attacks.Keys); Assert.Contains(w.To, SaddleFight.Attacks.Keys); });
}
