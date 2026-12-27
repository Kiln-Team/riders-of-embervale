// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using System.Text.Json;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

public sealed class SaddleFightTests
{
    private const string Sword = "SM_Attack_Sword_Shield_FullBody/", Long = "SM_Attack_Hammer_FullBody/", Great = "SM_Attack_Greatsword_FullBody/", Pair = "SM_Attack_Dual_Daggers_FullBody/", Block = "SM_Main/Block_FullBody";
    private static readonly FrozenDictionary<string, uint> Ids = SaddleAim.States.Concat(SaddleFight.States).Select((s, i) => (s.Name, Id: 1000 + (uint)i)).ToFrozenDictionary(s => s.Name, s => s.Id);
    private static readonly FrozenDictionary<uint, string> Names = Ids.ToFrozenDictionary(i => i.Value, i => i.Key);
    private static readonly FrozenDictionary<string, uint> Attacks = SaddleFight.Attacks.Keys.Select((n, i) => (n, Id: 5000 + (uint)i)).ToFrozenDictionary(a => a.n, a => a.Id);
    private static readonly Strikes Blows = new(Ids, a => [Attacks[a]]);

    /// <summary>A rider with a weapon, and as much of the player's graph as a blow meets (<see cref="SaddleAimTests"/> has the rules of it): a layer is let go of in the first picture in which the graph
    /// knows the number of the legs, and by itself 0.3 s before its clip is over. The game says what a move does with the body only once, as the move begins: whatever is put there stays there.</summary>
    private sealed class Fighter
    {
        internal const uint Canter = 1, Gallop = 2, Spell = 52;
        private const double Step = 1 / 60.0;
        private static readonly AimPlaces Places = new(Action: 0, Plays: 4, Abilities: 0, Shown: 0, Restarts: 4, Events: 8, Event: 8, Counter: 4, Next: 56, Arms: 0, Bow: 1, Staff: 2, Wand: 3);
        private readonly AimGraph _graph = new(Places, new AimLayers(Ids), new[] { Canter, Gallop }.ToFrozenSet(), new[] { Canter, Gallop }.ToFrozenSet(), FrozenDictionary<uint, AimCast>.Empty,
            Blows.Actions.Append(Spell).ToFrozenDictionary(a => a, _ => AimCast.None), Blows);
        private readonly SeatRuns _runs = new();
        private readonly byte[] _actor = new byte[8], _body = new byte[64], _seen = new byte[5];
        private uint _count = 7;
        private double _now, _began = double.NaN;
        internal AimTold Told = new(Canter, 0, 0, Ids[AimSeat.Turn(0)], AimArms.Shield);
        internal uint Legs;
        internal int Begins, Whole, Cut;
        /// <summary>When a blow began for whoever counts its hits (<see cref="RiderReach"/>), and not only for the eye.</summary>
        internal List<double> Counts { get; } = [];
        internal double Now => _now;
        internal List<string> Sent { get; } = [];
        /// <summary>What was sent of our blows alone.</summary>
        internal IEnumerable<string> Struck => Sent.Where(n => n.StartsWith(SaddleFight.Root, StringComparison.Ordinal)).Select(n => n[SaddleFight.Root.Length..]);

        /// <summary>The game's move for so long: it begins with a new count.</summary>
        internal Fighter Does(string? attack, double seconds, bool counts = true)
        {
            Starts(attack is null ? Told.Pose : Attacks[attack], counts);
            return Goes(seconds);
        }

        /// <summary>A swing with a wand, which has no state for the body.</summary>
        internal Fighter Wields(uint action, double seconds)
        {
            Starts(action, counts: false);
            return Goes(seconds);
        }

        private void Starts(uint action, bool counts = true)
        {
            BitConverter.TryWriteBytes(_actor, action);
            if (action != 0) BitConverter.TryWriteBytes(_body, action);
            if (counts) BitConverter.TryWriteBytes(_body.AsSpan(4), BitConverter.ToUInt32(_body, 4) + 1);
        }

        /// <summary>They are on the horse no more: they got off, were thrown, or it died.</summary>
        internal Fighter GetsOff()
        {
            Told = AimTold.Off;
            return this;
        }

        internal Fighter Goes(double seconds)
        {
            for (var end = _now + seconds; _now < end - 1e-9; _now += Step)
            {
                Works();
                for (var picture = 0; picture < 3; picture++) Draw();
            }
            return this;
        }

        internal Fighter Gait(uint pose)
        {
            Told = Told with { Pose = pose };
            return this;
        }

        /// <summary>The body as it is now, and what the graph saw of it.</summary>
        internal (byte[] Actor, byte[] Body) Kept() => ([.. _actor], [.. _body]);

        /// <summary>The player's own game gets an older body from the server and works out the steps since then once more.</summary>
        internal void Again((byte[] Actor, byte[] Body) from, params (string? Attack, int Steps)[] steps)
        {
            from.Actor.CopyTo(_actor, 0);
            from.Body.CopyTo(_body, 0);
            foreach (var (attack, count) in steps)
            {
                Starts(attack is null ? Told.Pose : Attacks[attack]);
                for (var i = 0; i < count; i++) Works();
            }
        }

        private void Works()
        {
            _actor[4] = 1;
            if (_graph.Step(_runs, new EntityId(5), Told, ref _actor[0], ref _body[0], _now) is not { } change) return;
            _graph.Write(change, Told, ref _body[0]);
            if (change is { Blow: not 0, Again: false }) Counts.Add(_now);
        }

        /// <summary>Something of the game's own on top.</summary>
        internal Fighter Hit()
        {
            Places.Send(ref _body[0], 77);
            return this;
        }

        private void Draw()
        {
            var (id, count) = (BitConverter.ToUInt32(_body), BitConverter.ToUInt32(_body, 4));
            var known = id != AimGraph.Unknown;
            if (known && (id != Legs || count != _count)) (Legs, Begins) = (id, Begins + 1);
            _count = count;
            if (!double.IsNaN(_began) && known) (_began, Cut) = (double.NaN, Cut + 1);
            if (!double.IsNaN(_began) && _now - _began >= SaddleFight.Seconds[_clip] / _speed - 0.3) (_began, Whole) = (double.NaN, Whole + 1);
            for (var i = 0; i < 5; i++)
            {
                var slot = (_body[56] + i) % 5;
                if (_body[12 + 8 * slot] == _seen[slot]) continue;
                _seen[slot] = _body[12 + 8 * slot];
                Sent.Add(Names.GetValueOrDefault(BitConverter.ToUInt32(_body, 8 + 8 * slot), "the game's"));
                if (SaddleFight.States.FirstOrDefault(s => s.Name == Sent[^1]) is not ({ } name, { } state)) continue;
                (_began, _speed, _clip) = (_now, state.Speed!.Value, SaddleFight.Seconds.Keys.Where(k => name.StartsWith(k, StringComparison.Ordinal)).MaxBy(k => k.Length)!);
            }
        }

        private double _speed;
        private string _clip = "";
    }

    /// <summary>The arms at rest: right before a swing it is the attack's mark, after it the reins again.</summary>
    private static readonly string[] Rests = [SaddleAim.Lower, SaddleAim.LowerStaff, SaddleAim.LowerCast];

    [Fact]
    public void ABlowPlaysToItsEndOverTheRidingClip()
    {
        var rider = new Fighter().Goes(1);
        Assert.Empty(rider.Sent);
        rider.Does(Sword + "Attack_Sword_Shield_01", 1.6).Does(null, 0.5);
        Assert.Equal([SaddleAim.Lower, "saddle_hit_right", SaddleAim.Lower], rider.Sent);   // its mark, the swing, and the reins again
        Assert.Equal((Fighter.Canter, 1, 1, 0), (rider.Legs, rider.Begins, rider.Whole, rider.Cut));
    }

    [Fact]
    public void OneBlowFollowsTheOther()
    {
        var rider = new Fighter().Goes(1);
        foreach (var n in new[] { "01", "02", "03", "01", "01" }) rider.Does(Sword + "Attack_Sword_Shield_" + n, 0.7);
        Assert.Equal(["right", "left", "down", "right", "down", "right"], rider.Struck);      // the last one is the first of the chain again, and that swing still plays: another one for a step
        Assert.Equal((1, 0), (rider.Begins, rider.Cut));
    }

    [Fact]
    public void ABlowBeganTooSoonAfterANewGaitBeginsOnceMore()
    {
        var rider = new Fighter().Goes(1).Gait(Fighter.Gallop).Does(null, 0.05);
        var pressed = rider.Now;
        rider.Does(Sword + "Attack_Heavy", 2.4);
        Assert.Equal(["heavy", "heavy"], rider.Struck);
        Assert.Equal([pressed], rider.Counts);                                              // the game's hit comes when it comes, from the first time on
        Assert.Equal((Fighter.Gallop, 1), (rider.Legs, rider.Whole));
    }

    [Fact]
    public void ANewGaitInTheMiddleOfABlowEndsItAndItIsNotStruckTwice()
    {
        var rider = new Fighter().Goes(1).Does(Sword + "Attack_Sword_Shield_01", 0.5).Gait(Fighter.Gallop).Goes(1.1);
        Assert.Equal(["right"], rider.Struck);
        Assert.Equal((Fighter.Gallop, 1), (rider.Legs, rider.Cut));
    }

    [Fact]
    public void WhatTheGameSendsOnTopDoesNotBeginTheBlowAgain()
    {
        var rider = new Fighter().Goes(1).Does(Sword + "Attack_Heavy", 0.6).Hit().Goes(1.5);
        Assert.Equal(["heavy"], rider.Struck);
    }

    [Theory]
    [InlineData("Attack_Sword_Shield_01", 0, "right")]
    [InlineData("Attack_Sword_Shield_02", 30, "left")]
    [InlineData("Attack_Sword_Shield_01", -60, "left")]
    [InlineData("Attack_Sword_Shield_02", -90, "back_left")]
    [InlineData("Attack_Sword_Shield_03", -90, "down_left")]
    [InlineData("Attack_Sword_Shield_02", 60, "back_right")]
    [InlineData("Attack_Sword_Shield_03", 90, "down_right")]
    [InlineData("Attack_Heavy", -60, "heavy_left")]
    [InlineData("Attack_Heavy", -30, "heavy")]
    [InlineData("Attack_Heavy", 90, "heavy_right")]
    public void ABlowGoesToTheSideTheyLookTo(string attack, int look, string ours)
    {
        var rider = new Fighter();
        rider.Told = rider.Told with { Turn = Ids[AimSeat.Turn(look)] };
        rider.Goes(1).Does(Sword + attack, 0.5);
        rider.Told = rider.Told with { Turn = Ids[AimSeat.Turn(-look)] };                   // they look elsewhere: the blow goes on
        rider.Goes(0.5);
        Assert.Equal([ours], rider.Struck);
        Assert.DoesNotContain(rider.Sent, n => n.StartsWith("saddle_aim_turn", StringComparison.Ordinal));
    }

    /// <summary>Forward along that side, back, and from above: whoever strikes on to one side sees each blow begin, and none of them twice in a row.</summary>
    [Fact]
    public void ThreeOfAChainToOneSideAreThreeBlows()
    {
        foreach (var (chain, names) in new[] { (Sword + "Attack_Sword_Shield_", "left back_left down_left"), (Long + "Attack_Axe_", "left_both back_both_left down_both_left"), (Great + "Attack_Greatsword_", "left_both back_both_left down_both_left") })
        {
            var rider = new Fighter();
            rider.Told = rider.Told with { Turn = Ids[AimSeat.Turn(-90)], Arms = AimArms.Long };
            rider.Goes(1);
            foreach (var n in new[] { "01", "02", "03", "01" }) rider.Does(chain + n, 0.7, counts: false);          // whether the game counts another one anew or not
            var blows = names.Split(' ');
            Assert.Equal([.. blows, blows[0]], rider.Struck);
        }
    }

    /// <summary>A player's own game works steps out again from what the server said. The same steps have to come out the same, or the swing would begin anew with every word from the server.</summary>
    [Fact]
    public void StepsWorkedOutAgainComeOutTheSame()
    {
        const string first = Sword + "Attack_Sword_Shield_01", second = Sword + "Attack_Sword_Shield_02";
        var rider = new Fighter().Goes(1);
        var before = rider.Kept();
        rider.Does(first, 0.1);
        var (_, body) = rider.Kept();
        rider.Again(before, (first, 6));
        Assert.Equal(body, rider.Kept().Body);
        rider.Goes(0.5);
        before = rider.Kept();
        rider.Does(second, 0.1);
        (_, body) = rider.Kept();
        rider.Again(before, (second, 6));
        Assert.Equal(body, rider.Kept().Body);
        rider.Goes(0.5).Does(second, 0.1);                                                  // the same once more, in the middle of it
        Assert.Equal(["right", "left", "down", "left"], rider.Struck);
        Assert.Equal(0, rider.Cut);
    }

    [Fact]
    public void AGuardIsUpForAsLongAsTheKeyIsDown()
    {
        var rider = new Fighter().Goes(1).Does(Block, 5);
        Assert.Equal(["guard"], rider.Struck);
        rider.Gait(Fighter.Gallop).Goes(3);
        Assert.Equal(["guard", "guard"], rider.Struck);                                     // let go of for the new gait, and up again
        Assert.Equal(1, rider.Cut);
        rider.Does(null, 0.5);
        Assert.Equal(SaddleAim.Lower, rider.Sent[^1]);
    }

    /// <summary>The number the graph doesn't know leaves the legs where they are, and the game doesn't take it away before the attack is over: for a guard, as long as the key is down.</summary>
    [Theory]
    [InlineData(Block)]
    [InlineData(Sword + "Attack_Heavy")]
    [InlineData("SM_Main/Attack_Skill_Kick_FullBody")]
    public void WhoeverIsOffTheHorseInTheMiddleOfItSitsNoMore(string attack)
    {
        var rider = new Fighter().Goes(1).Does(attack, 0.5);
        Assert.Equal(Fighter.Canter, rider.Legs);
        rider.GetsOff().Goes(0.1);
        Assert.Equal(Attacks[attack], rider.Legs);
        var begins = rider.Begins;
        rider.Goes(1);
        Assert.Equal((Attacks[attack], begins), (rider.Legs, rider.Begins));                // the game's own move, once
        Assert.True(rider.Sent.Count == 0 || rider.Sent[^1] == SaddleAim.Lower);
    }

    /// <summary>A wand's swing is let be, as it was before there were blows: it plays to its end on the way down, and the game's own legs come after it.</summary>
    [Theory]
    [InlineData(0u)]
    [InlineData(Fighter.Spell)]
    public void AWandsSwingPlaysOnForWhoeverGetsOff(uint action)
    {
        var rider = new Fighter();
        rider.Told = rider.Told with { Arms = AimArms.Wand };
        rider.Goes(1).Wields(action, 0.5);
        var begins = rider.Begins;
        rider.GetsOff().Goes(0.9);
        Assert.Equal((Fighter.Canter, begins), (rider.Legs, rider.Begins));
    }

    [Fact]
    public void WhoeverHasLeftIsForgotten()
    {
        var (runs, rider) = (new SeatRuns(), new EntityId(5));
        for (var i = 0; i < 30; i++) runs.Step(rider, 1, 3, i / 60.0, false, true, new Strike(9, 9, 9, 0, double.PositiveInfinity, true), 7);
        Assert.True(runs.Swings(rider, 1000));                                              // a guard has no end of its own
        runs.Forget(rider);
        Assert.False(runs.Swings(rider, 1000));
    }

    /// <summary>With empty hands the game strikes too, and they stood up on the horse for it.</summary>
    [Fact]
    public void FistsLeaveThemInTheSaddleToo()
    {
        const string fists = "SM_Melee_Attack_FullBody/Attack_Unarmed_FullBody";
        var rider = new Fighter();
        rider.Told = rider.Told with { Arms = AimArms.None };
        rider.Goes(1).Does(fists, 1.2).Does(fists, 1.2).Does(null, 0.5);
        Assert.Equal(["knife_right", "knife_left", "knife_right"], rider.Struck);            // the game has the same attack for both, and the other hand for a step between
        Assert.Equal((Fighter.Canter, 1, 2, 0), (rider.Legs, rider.Begins, rider.Whole, rider.Cut));
    }

    [Fact]
    public void AMoveWithoutABlowOfOursLeavesThemInTheSaddle()
    {
        var rider = new Fighter().Goes(1).Does("SM_Main/Attack_Skill_Kick_FullBody", 1).Does(null, 1);
        Assert.Equal((Fighter.Canter, 1), (rider.Legs, rider.Begins));
        Assert.Empty(rider.Sent);
    }

    [Theory]
    [InlineData(Block, AimArms.Shield, "guard")]
    [InlineData(Block, AimArms.Blade, "guard_single")]
    [InlineData(Block, AimArms.Pair, "guard_single")]
    [InlineData(Block, AimArms.Long, "guard_both")]
    [InlineData("SM_Main/Sneak_Attack_FullBody", AimArms.Blade, "heavy")]
    [InlineData("SM_Main/Sneak_Attack_FullBody", AimArms.Long, "heavy_both")]
    [InlineData(Long + "Attack_Axe_01", AimArms.Long, "right_both")]
    [InlineData(Great + "Attack_Greatsword_Heavy", AimArms.Long, "heavy_both")]
    [InlineData(Pair + "Attack_Dual_Daggers_02", AimArms.Pair, "knife_left")]
    [InlineData(Sword + "Attack_Sword_Shield_03", AimArms.None, "down")]                    // the server's word on what they hold hasn't come yet
    internal void ABlowFitsWhatIsInHand(string attack, AimArms arms, string ours)
    {
        Assert.Equal(SaddleFight.Root + ours, SaddleFight.Of(attack, arms).Layer);
        Assert.Equal(Ids[SaddleFight.Root + ours], Blows.Of(Attacks[attack], arms)!.Value.Ahead);
    }

    [Fact]
    public void EverySwingIsStruckByOneOfTheGamesMoves()
    {
        var ours = SaddleFight.States.Select(s => s.Name).ToArray();
        Assert.Equal(ours.Length, ours.Distinct().Count());
        Assert.Equal(ours.Order(StringComparer.Ordinal), SaddleFight.Attacks.Keys.SelectMany(a => Enum.GetValues<AimArms>().SelectMany(h => Enum.GetValues<BlowSide>().Select(b => SaddleFight.Of(a, h, b).Layer))).OfType<string>().Distinct().Order(StringComparer.Ordinal));
        Assert.Null(Strikes.None.Of(5000, AimArms.Blade));
        Assert.Null(Blows.Of(4999, AimArms.Blade));                                         // a dance is none
    }

    [Fact]
    public void EachSideHasASwingOfItsOwn()
    {
        Assert.Equal((BlowSide.Left, BlowSide.Ahead, BlowSide.Right), (Blows.SideOf(Ids[AimSeat.Turn(-60)]), Blows.SideOf(Ids[AimSeat.Turn(30)]), Blows.SideOf(Ids[AimSeat.Turn(90)])));
        Assert.Equal(BlowSide.Ahead, Blows.SideOf(0));
        Assert.All(SaddleFight.Sides, s =>
        {
            Assert.Contains("left", s.Value.Left, StringComparison.Ordinal);
            Assert.Contains("right", s.Value.Right, StringComparison.Ordinal);
        });
        Assert.All(Rests, n => Assert.True(Ids.ContainsKey(n)));
    }

    /// <summary>34 ways lead into the machine our swings lie in, and the game has five of them. One stays for other mods, whatever comes.</summary>
    [Fact]
    public void ThereIsRoomLeftBesideOurSwings() => Assert.Equal(1, 34 - 5 - SaddleFight.States.Count());

    [Fact]
    public void EveryClipOfABlowIsPackedAndTakesAsLongAsItSays()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "assets", "assets.json"))) root = Path.GetDirectoryName(root)!;
        using var pack = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "assets", "assets.json")));
        var packed = pack.RootElement.GetProperty("entries").EnumerateArray().Where(e => Path.GetFileName(e.GetProperty("file").GetString()!).StartsWith("clip_rider_" + SaddleFight.Root, StringComparison.Ordinal))
            .ToDictionary(e => e.GetProperty("guid").GetString()!, e => e.GetProperty("file").GetString()!);
        Assert.Equal(packed.Keys.Order(StringComparer.Ordinal), SaddleFight.States.Select(s => s.State.Clip).Distinct().Order(StringComparer.Ordinal));
        Assert.All(SaddleFight.Seconds, s =>
        {
            var bytes = File.ReadAllBytes(Path.Combine(root, "assets", packed[SaddleAim.ClipOf(s.Key)]));
            Assert.Equal($"clip_rider_{s.Key}.bin", Path.GetFileName(packed[SaddleAim.ClipOf(s.Key)]));
            Assert.Equal(s.Value, BitConverter.ToUInt16(bytes, 0x26) / (double)BitConverter.ToUInt16(bytes, 0x24), 1.5 / 60);
        });
    }
}
