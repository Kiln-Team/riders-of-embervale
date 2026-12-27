// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// The server and the rider's own game, each with its own copy of the rider's body and of <see cref="SeatRuns"/>. The rider's own game is ahead by the way there and back: with every step it takes the body as the
/// server had it that long ago and works out all steps since then once more. What our code remembers is not taken back with it. The rider sees only what comes out of that, and of a swing that is asked for
/// again while it plays they see nothing: the graph has no way from a state into itself (measured with the game's own graph code; a wand has a second state for that).
/// </summary>
public sealed class SaddleFightBothSidesTests
{
    private const string Sword = "SM_Attack_Sword_Shield_FullBody/Attack_Sword_Shield_0", Heavy = "SM_Attack_Sword_Shield_FullBody/Attack_Heavy", Axe = "SM_Attack_Hammer_FullBody/Attack_Axe_0", Dagger = "SM_Attack_Dual_Daggers_FullBody/Attack_Dual_Daggers_0";
    private static readonly FrozenDictionary<string, uint> Ids = SaddleAim.States.Concat(SaddleFight.States).Select((s, i) => (s.Name, Id: 1000 + (uint)i)).ToFrozenDictionary(s => s.Name, s => s.Id);
    private static readonly FrozenDictionary<uint, string> Names = Ids.ToFrozenDictionary(i => i.Value, i => i.Key);
    private static readonly FrozenDictionary<string, uint> Attacks = SaddleFight.Attacks.Keys.Select((n, i) => (n, Id: 5000 + (uint)i)).ToFrozenDictionary(a => a.n, a => a.Id);
    private const uint Canter = 1, Gallop = 2;
    private const double Step = 1 / 60.0;
    /// <summary>The graph leaves a swing by itself so many seconds before its end.</summary>
    private const double LetsGo = 0.3;
    private static readonly AimPlaces Places = new(Action: 0, Plays: 4, Abilities: 0, Shown: 0, Restarts: 4, Events: 8, Event: 8, Counter: 4, Next: 56, Arms: 0, Bow: 1, Staff: 2, Wand: 3);

    /// <summary>What the game keeps and takes back: the action, the body, when the action is over and when Kiln seats them again.</summary>
    private sealed record Body(byte[] Actor, byte[] Graph, int Ends, int Seats)
    {
        internal Body Copy() => this with { Actor = [.. Actor], Graph = [.. Graph] };
    }

    /// <param name="Attack">The attack that begins in this step.</param>
    /// <param name="Lasts">Steps until it is over, if no other begins before.</param>
    private readonly record struct Press(int At, string Attack, int Lasts);

    private sealed class Side(bool server, IReadOnlyList<Press> presses, int seatsAfter)
    {
        private readonly Strikes _blows = new(Ids, a => [Attacks[a]]);
        private readonly SeatRuns _runs = new();
        private AimGraph? _graph;
        internal AimTold Told = new(Canter, 0, 0, 0, AimArms.Shield);

        /// <summary>One step of the game, and what we do after it.</summary>
        internal Body Works(Body b, int step, double now)
        {
            _graph ??= new(Places, new AimLayers(Ids), new[] { Canter, Gallop }.ToFrozenSet(), new[] { Canter, Gallop }.ToFrozenSet(), FrozenDictionary<uint, AimCast>.Empty, _blows.Actions.ToFrozenDictionary(a => a, _ => AimCast.None), _blows);
            var next = b.Copy();
            if (presses.Where(p => p.At == step).Cast<Press?>().FirstOrDefault() is { } press)
            {
                Begins(next, Attacks[press.Attack]);
                next = next with { Ends = step + press.Lasts, Seats = int.MaxValue };
            }
            else if (step == next.Ends)
            {
                BitConverter.TryWriteBytes(next.Actor, 0u);
                next = next with { Ends = int.MaxValue, Seats = step + seatsAfter };
            }
            // Only the server knows Kiln's pose. The rider's own game has it from there.
            else if (server && step >= next.Seats)
            {
                Begins(next, Told.Pose);
                next = next with { Seats = int.MaxValue };
            }
            next.Actor[4] = 1;
            if (_graph.Step(_runs, new EntityId(5), Told, ref next.Actor[0], ref next.Graph[0], now) is { } change) _graph.Write(change, Told, ref next.Graph[0]);
            return next;
        }

        internal static void Begins(Body b, uint state)
        {
            BitConverter.TryWriteBytes(b.Actor, state);
            BitConverter.TryWriteBytes(b.Graph, state);
            BitConverter.TryWriteBytes(b.Graph.AsSpan(4), BitConverter.ToUInt32(b.Graph, 4) + 1);
        }
    }

    /// <summary>Plays it through. The swings the rider's own game shows, with the step of each, and in how many pictures the legs were in a state of the game's.</summary>
    private static (List<(int Step, string Swing)> Seen, int Stood) Play(IReadOnlyList<Press> presses, int lag, int seatsAfter = 2, Action<int, Side, Side>? each = null)
    {
        var (server, own) = (new Side(true, presses, seatsAfter), new Side(false, presses, seatsAfter));
        var first = new Body(new byte[8], new byte[64], int.MaxValue, int.MaxValue);
        BitConverter.TryWriteBytes(first.Graph.AsSpan(4), 7u);
        Side.Begins(first, Canter);
        var (told, seen, counters, stood) = (new List<Body> { first }, new List<(int Step, string Swing)>(), new byte[5], 0);
        var (plays, until) = ("", 0.0);
        for (var step = 1; step < presses[^1].At + 200; step++)
        {
            var now = step * Step;
            each?.Invoke(step, server, own);
            told.Add(server.Works(told[^1], step, now));
            // The step the server's last word is from, and all since then.
            var from = Math.Max(0, step - lag);
            var mine = told[from];
            for (var again = from + 1; again <= step; again++) mine = own.Works(mine, again, now);
            if (lag == 0) mine = own.Works(told[step - 1], step, now);
            var legs = BitConverter.ToUInt32(mine.Graph);
            if (legs != AimGraph.Unknown && legs >= 1000) stood++;
            var fresh = new List<string>();
            for (var i = 0; i < 5; i++)
            {
                var slot = (mine.Graph[56] + i) % 5;
                if (mine.Graph[12 + 8 * slot] == counters[slot]) continue;
                counters[slot] = mine.Graph[12 + 8 * slot];
                if (Names.GetValueOrDefault(BitConverter.ToUInt32(mine.Graph, 8 + 8 * slot)) is { } name && name.StartsWith(SaddleFight.Root, StringComparison.Ordinal))
                    fresh.Add(name);
            }
            // Of two in one picture the graph takes only one: another one between two equal swings needs a picture of its own (measured, out/melee/lab/gap.log).
            if (fresh.Count == 0 || fresh[^1] == plays && now < until) continue;
            (plays, until) = (fresh[^1], now + SaddleFight.Lasts(fresh[^1]) - LetsGo);
            seen.Add((step, plays[SaddleFight.Root.Length..]));
        }
        // Another one for a single step, and then the one from before it: that is one blow, which begins with it.
        for (var i = seen.Count - 2; i > 0; i--)
        {
            if (seen[i + 1].Step - seen[i].Step != 1) continue;
            Assert.Equal(seen[i - 1].Swing, seen[i + 1].Swing);
            Assert.Equal(SaddleFight.Between(SaddleFight.Root + seen[i + 1].Swing), SaddleFight.Root + seen[i].Swing);
            seen[i] = (seen[i].Step, seen[i + 1].Swing);
            seen.RemoveAt(i + 1);
        }
        return (seen, stood);
    }

    public static TheoryData<int, int, string, int, int> SixOfTheSame()
    {
        var all = new TheoryData<int, int, string, int, int>();
        foreach (var lag in new[] { 0, 1, 2, 6, 12 })
            foreach (var seats in new[] { 0, 1, 2, 5 })
                foreach (var (attack, lasts) in new[] { (Sword + "1", 100), (Heavy, 148), (Axe + "1", 115), (Dagger + "1", 97) })
                    foreach (var pause in new[] { 3, 60 }) all.Add(lag, seats, attack, lasts, lasts + pause);
        return all;
    }

    /// <summary>The key six times, each time after the last blow is over: six blows, on the rider's own screen too.</summary>
    [Theory]
    [MemberData(nameof(SixOfTheSame))]
    public void EveryPressIsABlowOnTheRidersOwnScreen(int lag, int seats, string attack, int lasts, int apart)
    {
        var presses = Enumerable.Range(0, 6).Select(i => new Press(60 + i * apart, attack, lasts)).ToArray();
        var (seen, stood) = Play(presses, lag, seats);
        Assert.Equal(presses.Select(p => p.At), seen.Select(s => s.Step));
        Assert.Equal(0, stood);
    }

    /// <summary>A chain: the next begins before the last is over.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(12)]
    public void EveryBlowOfAChainIsSeenOnce(int lag)
    {
        var presses = Enumerable.Range(0, 6).Select(i => new Press(60 + i * 33, Sword + (1 + i % 3), 100)).ToArray();
        var (seen, stood) = Play(presses, lag);
        Assert.Equal(["right", "left", "down", "right", "left", "down"], seen.Select(s => s.Swing));
        Assert.Equal(presses.Select(p => p.At), seen.Select(s => s.Step));
        Assert.Equal(0, stood);
    }

    /// <summary>Every way from one blow of the game into the next, and once more to where it began, for a look ahead and to each side: each is seen, at the moment it begins.</summary>
    [Theory, MemberData(nameof(SaddleFightChainTests.Chains), MemberType = typeof(SaddleFightChainTests))]
    public void EveryBlowIsSeenWhateverCameBeforeIt(string from, string to, double after)
    {
        foreach (var arms in SaddleFightChainTests.Hands(from))
            foreach (var look in new[] { 0, -90, 90 })
                foreach (var lag in new[] { 0, 6 })
                {
                    var apart = (int)Math.Ceiling(after / Step);
                    Press[] presses = [new(60, from, 400), new(60 + apart, to, 400), new(60 + 2 * apart, from, 400), new(60 + 3 * apart, to, 400)];
                    var (seen, _) = Play(presses, lag, each: (_, server, own) => server.Told = own.Told = own.Told with { Arms = arms, Turn = Ids.GetValueOrDefault(AimSeat.Turn(look)) });
                    Assert.True(presses.Select(p => p.At).SequenceEqual(seen.Select(s => s.Step)), $"{arms}, looks to {look}, lag {lag}: pressed at {string.Join(' ', presses.Select(p => p.At))}, seen {string.Join(' ', seen)}");
                }
    }

    /// <summary>They hit, turn their head and hit again. What comes between is the same for the server and for the rider's own game.</summary>
    [Theory]
    [InlineData(Sword, 33)]
    [InlineData(Axe, 50)]
    [InlineData(Dagger, 26)]
    public void WhoTurnsTheirHeadBetweenTwoBlowsSeesBoth(string chain, int apart)
    {
        int[] looks = [0, -90, 90];
        foreach (var lag in new[] { 0, 1, 6, 12 })
            foreach (var one in looks)
                foreach (var next in looks)
                {
                    var presses = Enumerable.Range(0, 6).Select(i => new Press(60 + i * apart, chain + (1 + i % 3), 100)).ToArray();
                    void Turns(int step, Side server, Side own)
                    {
                        var now = (step - 60 + apart / 2) / apart % 2 == 0 ? one : next;
                        server.Told = own.Told = own.Told with { Arms = chain == Axe ? AimArms.Long : chain == Dagger ? AimArms.Pair : AimArms.Blade, Turn = Ids.GetValueOrDefault(AimSeat.Turn(now)) };
                    }
                    var (seen, _) = Play(presses, lag, each: Turns);
                    Assert.True(presses.Select(p => p.At).SequenceEqual(seen.Select(s => s.Step)), $"{one} then {next}, lag {lag}: pressed at {string.Join(' ', presses.Select(p => p.At))}, seen {string.Join(' ', seen)}");
                }
    }
}
