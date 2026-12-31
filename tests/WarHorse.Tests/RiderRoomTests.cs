// SPDX-License-Identifier: MIT
using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Every state costs memory for each player in view: the poses of the animals share theirs.</summary>
public sealed class RiderRoomTests(ITestOutputHelper said)
{
    private static readonly string[] Animals = ["croc", "fox", "leopard", "scorpion", "turtle"];

    private static RiderClips Rider(string key) => Mounts.Find(key)!.Rider;

    /// <summary>Everything of ours in the one machine that takes poses, against what we allow ourselves. Before they shared their places it was 473.</summary>
    [Fact]
    public void AllPosesFitIntoTheGamesGraph()
    {
        var all = Places(out var parts);
        said.WriteLine($"PLACES {all.Length} of {RiderRoom.Most}: {parts}");
        foreach (var some in RiderRoom.States.Chunk(12)) said.WriteLine("PLACE " + string.Join("; ", some.Select(state => $"{state.Name} {state.BlendIn} {string.Join(",", state.Seats.Where(seat => seat.Way is null).Select(seat => seat.Full).Where(name => !name.Contains("aims")))}")));
        Assert.Equal(all.Length, all.Distinct(StringComparer.Ordinal).Count());
        Assert.True(all.Length <= RiderRoom.Most, $"{all.Length}: {parts}");
    }

    /// <summary>What the animals still get, all of it at once: the leopard's pounce and her taming, the scorpion's guard and its sting in the ground, the turtle's shell, the crocodile's roll and its lying low.
    /// Whether that fits is known before anybody builds it.</summary>
    [Fact]
    public void WhatIsPlannedFitsToo()
    {
        (string What, string Key, string Clips)[] more =
        [
            ("the leopard's pounce", "leopard", "pounce_spring pounce_hit pounce_rake pounce_miss"), ("the leopard's taming", "leopard", "idle_watch"),
            ("the scorpion's guard", "scorpion", "guard guard_up guard_down guard_hit"), ("the scorpion's taming", "scorpion", "sting_stuck sting_free claw_left claw_right stab_left stab_right"),
            ("the turtle's shell", "turtle", "shell shell_in shell_out shell_hit shell_water shell_water_in shell_water_out shell_water_hit"),
            ("the crocodile's roll", "croc", "roll roll_miss roll_slip roll_water roll_water_miss roll_water_slip"), ("the crocodile's lying low", "croc", "lie lie_in lie_out lie_walk low low_swim"),
        ];
        var files = Animals.ToDictionary(key => key, key => JsonNode.Parse(Mounts.Files()[key])!);
        foreach (var (what, key, clips) in more)
        {
            var own = files[key]["rider"]!["own"]!.AsArray();
            foreach (var clip in clips.Split(' ').Except(own.Select(one => one!.GetValue<string>())).ToArray()) own.Add(clip);
            using var _ = Mounts.With([.. files.Select(file => (file.Key, (string?)file.Value.ToJsonString()))]);
            var all = Places(out var parts);
            said.WriteLine($"PLACES {all.Length} of {RiderRoom.Most} with {what}: {parts}");
            Assert.True(all.Length <= RiderRoom.Most, $"with {what}: {all.Length}: {parts}");
        }
    }

    internal static string[] Places(out string parts)
    {
        string[] horses = [.. RiderPose.Clips.Select(c => RiderClips.StateFor(c.Name))];
        string[] wild = [.. WildPoses.All.Select(RiderClips.StateFor).Distinct().Except(RiderRoom.States.Select(s => s.Name))];
        string[] aims = [.. SaddleAim.States.Concat(SaddleFight.States).Where(s => s.State.Like.StartsWith("SM_Main/", StringComparison.Ordinal)).Select(s => s.State.Name)];
        string[] throwers = [.. HarpoonPoses.All.Select(RiderClips.StateFor)];
        string[] all = [.. horses, .. wild, .. aims, .. throwers, .. RiderRoom.States.Select(s => s.Name)];
        parts = $"{horses.Length} horse and pegasus, {wild.Length} wild, {aims.Length} aims, {throwers.Length} at a harpoon, {RiderRoom.States.Count} shared "
            + $"({string.Join(", ", RiderRoom.States.GroupBy(s => s.BlendIn).Select(g => $"{g.Key}: {g.Count()}"))})";
        return all;
    }

    /// <summary>What Kiln asks of a blend, wherever it lies: two clips or more. It refuses the whole state for one that has less, and all the ways up lie in one.</summary>
    [Fact]
    public void KilnTakesEveryStateOfTheirs()
    {
        List<string> wrong = [];
        foreach (var state in RiderRoom.States)
            if (RiderRoom.Pose(state) is { Blend: { } blend }) Asks(blend, state.Name);
            else Assert.NotNull(RiderRoom.Pose(state).Clip);
        Assert.Empty(wrong);
        // Some animal has a single way in one of them: that is what was refused.
        Assert.Contains(RiderRoom.States.Where(state => state.Timed).SelectMany(state => state.Seats.GroupBy(seat => seat.Whose)), one => one.Count() == 1);

        void Asks(PlayerAnimBlend blend, string where)
        {
            if (blend.Clips.Count + blend.Nested.Count < 2) wrong.Add($"{where}: {blend.Input} mixes {blend.Clips.Count + blend.Nested.Count}");
            foreach (var (at, one) in blend.Nested) Asks(one, $"{where}/{at}");
        }
    }

    /// <summary>Whoever is thrown down is in that as the blow lands, and not a fifth of a second later.</summary>
    [Fact]
    public void WhoIsThrownDownGoesOverIntoItAtOnce()
    {
        var struck = RiderRoom.States.Single(state => state.Name == RiderRoom.Struck);
        Assert.InRange(struck.BlendIn, 0, 0.08);
        var rider = Rider(WildCat.Key);
        Assert.Equal(["player_knocked", "player_thrown"], rider.AtOnce.Order());
        Assert.All(rider.OnFoot, name => Assert.Equal(rider.AtOnce.Contains(name), RiderRoom.Of(rider.Full(name))!.Value.State.Name == RiderRoom.Struck));
        Assert.All(struck.Seats.GroupBy(seat => seat.Whose), one => Assert.InRange(one.Count(), 1, 2));
    }

    [Fact]
    public void TheLogSaysWhichPosesHaveNoPlace()
    {
        Assert.Equal(("Riders' poses: 2 asked for, 2 have a place on the player's graph.", false), RiderStates.Places([("w", true, null), ("z", true, "")]));
        var shared = RiderRoom.States.First(state => state.Seats.Count is > 1 and <= 6);
        var (text, without) = RiderStates.Places([("w", true, null), ("t", false, "machine SM_Main is full"), (shared.Name, false, "machine SM_Main is full"), ("g", false, null)]);
        Assert.True(without);
        Assert.Equal($"Riders' poses: 4 asked for, 1 have a place on the player's graph. Without one: t, {shared.Name} [{string.Join(", ", shared.Seats.Select(seat => seat.Full))}] (machine SM_Main is full); g (not defined in this boot)", text);
    }

    [Fact]
    public void EveryPoseOfAnAnimalHasAPlaceOfItsOwn()
    {
        foreach (var rider in Animals.Select(Rider))
        {
            var places = rider.Names.Select(name => (Name: name, At: RiderRoom.Of(rider.Full(name))!.Value)).ToArray();
            Assert.All(places, p => Assert.Equal((rider.Whose, rider.ClipOf(p.Name)), (p.At.Seat.Animal, p.At.Seat.Clip)));
            // Two of one animal in one place, and the second would never begin: the graph is in that state already.
            Assert.Equal(places.Length, places.Select(p => (p.At.State.Name, p.At.Seat.Way, p.At.Seat.At)).Distinct().Count());
            // Only what is mixed there lies in one together, and nothing else of the same animal beside it.
            Assert.All(places.Where(p => !p.At.State.Timed).GroupBy(p => p.At.State.Name), state => Assert.Single(state.Select(p => p.At.Seat.At?.State ?? p.Name).Distinct()));
            Assert.All(places, p => Assert.Equal(p.Name.StartsWith("saddle_up_", StringComparison.Ordinal), p.At.State is { Timed: true, Name: RiderRoom.Up }));
            // In a gait the hips go with the back from the first moment on.
            Assert.All(places, p => Assert.InRange(p.At.State.BlendIn - (rider.FadeOf(rider.IsGait(p.Name) ? RiderPose.Walk : p.Name) ?? p.At.State.BlendIn), -0.0501, 0.0501));
        }
        Assert.All(DragonPoses.States, one =>
        {
            var (state, seat) = RiderRoom.Of(one.Name)!.Value;
            Assert.Equal((0, one.Clip), (seat.Whose, seat.Clip));
            Assert.InRange(state.BlendIn - DragonPoses.BlendsIn(one.Name), -0.0301, 0.0301);
        });
        Assert.Equal(DragonPoses.States.Count, DragonPoses.States.Select(one => RiderClips.StateFor(one.Name)).Distinct().Count());
        Assert.All(RiderRoom.States, state => Assert.Equal(state.Seats.Count, state.Seats.Select(seat => (seat.Whose, seat.Way, seat.At)).Distinct().Count()));
        // What the owner has ridden stays where it was.
        Assert.All(RiderPose.Clips, c => Assert.Null(RiderRoom.Of(c.Name)));
        Assert.All(RiderPose.Clips, c => Assert.Equal((0, RiderStates.NameOf(c.Name)), (RiderRoom.WhoseIs(c.Name), RiderClips.StateFor(c.Name))));
        Assert.All(DragonPoses.All, name => Assert.Equal(0, RiderRoom.WhoseIs(name)));
        Assert.Equal(Rider("fox").Whose, RiderRoom.WhoseIs("fox/saddle_walk"));
    }

    /// <summary>The gaits of an animal that goes in step lie in one state, in one row with those of another one. Everything else shares too, for each state costs memory for every player in view.</summary>
    [Fact]
    public void TheGaitsOfAnAnimalAreOneStateAndTheRestShares()
    {
        foreach (var mount in Animals.Select(key => Mounts.Find(key)!))
        {
            var rider = mount.Rider;
            string[] gaits = [.. rider.Names.Where(rider.IsGait)];
            Assert.Equal((mount.Key, mount.Clips.GoInStep), (mount.Key, gaits.Length > 0));
            var states = gaits.Select(name => RiderRoom.Of(rider.Full(name))!.Value.State).Distinct().ToArray();
            Assert.Equal(mount.Clips.GoInStep ? 1 : 0, states.Length);
            Assert.All(states, state => Assert.Equal(gaits.Select(rider.Full).Order(), state.Seats.Where(seat => seat.Whose == rider.Whose).Select(seat => seat.Full).Order()));
        }
        string With(string key) => string.Join(" ", RiderRoom.Of($"{key}/saddle_walk")!.Value.State.Seats.Select(seat => seat.Full.Split('/')[0]).Distinct().Order());
        Assert.Equal(("fox leopard", "fox leopard", "croc turtle", "croc turtle"), (With("leopard"), With("fox"), With("croc"), With("turtle")));
        // Seventeen ways over, and as many with a weapon up: those out of a gait in one state, and that out of standing in another, with other animals' in both.
        var cat = Mounts.Find("leopard")!;
        var ways = cat.Clips.Bridges.SelectMany(bridge => new[] { "saddle_" + bridge.Name, $"{AimSeat.Seats}_{bridge.Name}" }).Select(name => RiderRoom.Of(cat.Rider.Full(name))!.Value).ToArray();
        Assert.Equal((34, 2), (ways.Length, ways.Select(way => way.State).Distinct().Count()));
        Assert.All(ways, way => Assert.True(way.State is { BlendIn: 0.15, Mixed: false } && way.State.Seats.Any(seat => seat.Animal != cat.Rider.Whose)));
        var (mixed, alone) = (RiderRoom.States.Count(state => state.Mixed), RiderRoom.States.Count(state => !state.Mixed && state.Seats.Count == 1));
        said.WriteLine($"PLACES {mixed} for gaits and sitting still, {alone} more alone, of {RiderRoom.States.Count} of the animals' riders");
        Assert.Equal(2, mixed);
        // Kiln gives a pose two numbers of its own and refuses it with a third.
        Assert.All(RiderRoom.States, state => Assert.InRange(RiderRoom.Pose(state).Blend is { } blend ? Inputs(blend).Distinct().Count() : 0, 0, 2));
        Assert.All(RiderRoom.States, state => Assert.InRange(RiderRoom.Pose(state).Blend is { } blend ? Deep(blend) : 0, 0, 4));
        static IEnumerable<string> Inputs(PlayerAnimBlend blend) => blend.Nested.Values.SelectMany(Inputs).Prepend(blend.Input);
        static int Deep(PlayerAnimBlend blend) => 1 + blend.Nested.Values.Select(Deep).DefaultIfEmpty().Max();
    }

    /// <summary>The way over it came by still shows the clip it was, alone, whatever comes after it; and what comes shows its own.</summary>
    [Fact]
    public void WhatALeopardCameOverByStaysWhatItIs()
    {
        var cat = Mounts.Find("leopard")!;
        static Dictionary<string, double> Shows(string full, PoseSays says) => PoseAndCameraTests.Plays(RiderRoom.Pose(RiderRoom.Of(full)!.Value.State).Blend!, says);
        string[] all = [.. cat.Rider.Names.Select(cat.Rider.Full).Where(full => !RiderRoom.Of(full)!.Value.State.Timed)];
        string[] ways = [.. cat.Clips.Bridges.Select(bridge => cat.Rider.Full("saddle_" + bridge.Name))];
        Assert.InRange(all.Length, 80, 200);
        foreach (var over in ways)
        {
            var (state, seat) = RiderRoom.Of(over)!.Value;
            var crosses = RiderRoom.Says(over, new(4, 30, 60, 2));
            Assert.Equal(seat.Clip, Assert.Single(Shows(over, crosses)).Key);
            foreach (var next in all.Where(full => RiderRoom.Of(full)!.Value.State != state))
            {
                var says = RiderRoom.Says(next, crosses);
                Assert.Equal(RiderRoom.Of(next)!.Value.Seat.Clip, Assert.Single(Shows(next, says)).Key);
                // Only the seat may have changed, and with it whether it is the quiet one.
                if (!ways.Contains(next) && seat.At!.Value.Over > 0 && !next.Contains("_to_", StringComparison.Ordinal)) Assert.Equal(seat.Clip, Assert.Single(Shows(over, says with { Seat = 0 })).Key);
            }
        }
    }

    /// <summary>Outside its row a blend by the gait shows the right clip and goes on as fast as the one at its end: the legs of a trot at the walk's length (out/mounts/code/graph-ff/lengths_outside.log). So the number never leaves it,
    /// and whatever hangs under one number lasts as long as the rest of it.</summary>
    [Fact]
    public void TheNumberOfAGaitNeverLeavesItsRow()
    {
        var (gaits, ways) = (0, Animals.Select(Rider).SelectMany(rider => rider.Names.Select(rider.Full)).ToArray());
        foreach (var state in RiderRoom.States.Where(state => state.Mixed))
        {
            var pose = RiderRoom.Pose(state).Blend!;
            IEnumerable<PlayerAnimBlend> rows = pose.Input == Goes.Seat ? pose.Nested.Values : [pose];
            foreach (var blend in rows)
            {
                int[] row = [.. blend.Clips.Keys.Concat(blend.Nested.Keys).Select(int.Parse).Order()];
                Assert.Equal((Goes.Gait, null), (blend.Input, blend.Circular));
                foreach (var seat in state.Seats)
                    foreach (var before in ways.Where(full => full.StartsWith(seat.Full.Split('/')[0], StringComparison.Ordinal)))
                    {
                        Assert.Contains(RiderRoom.Says(seat.Full, RiderRoom.Says(before, default)).Gait, row.Select(at => (short)at));
                        gaits++;
                    }
            }
        }
        Assert.InRange(gaits, 1000, int.MaxValue);
    }

    /// <summary>The number stands exactly on one clip and jumps to the next: that one plays alone, at its own length (lab/README.md, "Do the shared poses keep their own length?").</summary>
    [Fact]
    public void EachNumberPlaysItsOwnClipAlone()
    {
        foreach (var state in RiderRoom.States.Where(state => state is { Timed: false, Mixed: false }))
        {
            var pose = RiderRoom.Pose(state);
            Assert.Equal((state.Name, true, false, (float)state.BlendIn), (pose.Name, pose.Loop, pose.Timed, pose.BlendIn));
            if (state.Seats is [{ Whose: 0 } hers])
            {
                Assert.Equal((hers.Clip, null), (pose.Clip, pose.Blend));
                continue;
            }
            var blend = pose.Blend!;
            Assert.Null(pose.Clip);
            Assert.Equal((RiderRoom.Whose, -1.0), (blend.Input, blend.Smoothing!.Value));
            Assert.All(state.Seats.Where(seat => seat.At is null), seat => Assert.Equal(seat.Clip, blend.Clips[$"{seat.Whose}"]));
            // The leopard's at both ends of its run.
            var twice = state.Seats.Any(seat => seat.Whose == RiderRoom.Crosses) ? 1 : 0;
            Assert.Equal(Math.Max(2, state.Seats.Select(seat => seat.Whose).Distinct().Count() + twice), blend.Clips.Count + blend.Nested.Count);
        }
        Assert.All(RiderRoom.States.Where(state => !state.Timed && state.Seats.Any(seat => seat.Whose != 0)), state => Assert.All(state.Seats, seat =>
            Assert.Equal(seat.Clip, Assert.Single(PoseAndCameraTests.Plays(RiderRoom.Pose(state).Blend!, RiderRoom.Says(seat.Full, default))).Key)));
        var up = RiderRoom.Pose(RiderRoom.States.Single(state => state.Name == RiderRoom.Up));
        Assert.Equal((false, true), (up.Loop, up.Timed));
        // Beside the ways up there is what they do on their feet, by the other number.
        var ups = up.Blend!.Nested.Where(one => !RiderRoom.IsBare(int.Parse(one.Key))).ToDictionary(one => one.Key, one => one.Value);
        Assert.Equal([2, 3, 4, 5, RiderRoom.Crosses], ups.Keys.Select(int.Parse).Order());
        // Twelve on each side, and for the four long ones those that go round them.
        Assert.All(Animals.Select(key => Mounts.Find(key)!), mount => Assert.Equal((RiderRoom.Way, -1.0, 2 * mount.Times.WalkUps.Length),
            (ups[$"{mount.Rider.Whose}"].Input, ups[$"{mount.Rider.Whose}"].Smoothing!.Value, ups[$"{mount.Rider.Whose}"].Clips.Count)));
        Assert.Equal([12, 15, 15, 17, 17], Animals.Select(key => Mounts.Find(key)!.Times.WalkUps.Length).Order());
        var bare = RiderRoom.Pose(RiderRoom.States.Single(state => state.Name == RiderRoom.BareUp));
        Assert.Equal((RiderRoom.Way, 24, 0, false, true, 0.2f), (bare.Blend!.Input, bare.Blend.Clips.Count, bare.Blend.Nested.Count, bare.Loop, bare.Timed, bare.BlendIn));
        // When the next pose comes, the number of the way is gone and the state fades out as the way 0. It is over by then: no other is shorter.
        Assert.All(Animals.Select(key => Mounts.Find(key)!).Append(Mounts.Default), mount =>
        {
            var first = (mount.Rider.Shared ? mount.Rider.Bare.First(WildPoses.IsUp) : mount.Rider.Names.First(name => name.StartsWith("saddle_up_", StringComparison.Ordinal)))[^1..];
            Assert.Equal(mount.Times.WalkUps.Min(way => way.Seconds), mount.Times.WalkUps.Single(way => way.Name == first).Seconds);
        });
    }

    /// <summary>Kiln sends the numbers of the pose that plays now. A pose that said none, and the one before it would go out as the dragon's: also a move that only one animal has says whose it is.</summary>
    [Fact]
    public void EveryPoseOfAnAnimalSaysWhoseItIs() => Assert.All(Animals.Select(Rider), rider => Assert.All(rider.Names, name =>
    {
        var (full, last) = (rider.Full(name), new PoseSays(3, 60, 60, 2));
        var (state, _) = RiderRoom.Of(full)!.Value;
        var whose = rider.Whose + (rider.At(name)?.Over ?? 0);
        Assert.Equal(whose, RiderRoom.WhoseIs(full));
        var says = RiderRoom.Says(full, last);
        Assert.Equal(whose, says.Whose);
        // Mixed by the gait it has two numbers of its own, and whose it is we say, for what is on its way out.
        if (state.Mixed) Assert.Contains(RiderRoom.Pose(state).Blend!.Input, new[] { Goes.Gait, Goes.Seat });
        else Assert.Equal(RiderRoom.Whose, RiderRoom.Pose(state).Blend!.Input);
        if (rider.At(name) is { } at)
        {
            Assert.Equal((at.Seat, state.Mixed ? 2 : 1, at.Gait ?? last.Gait), (says.Seat, says.Own, says.Gait));
            return;
        }
        // The gait they were in goes out with the numbers it had.
        Assert.Equal((last.Gait, last.Seat, 0), (says.Gait, says.Seat, says.Own));
    }));

    private static readonly PoseNumbers Numbers = new(At: 8, Each: 8, Count: 6, Id: 0, Value: 4);

    private static byte[] Body(params (uint Id, float Value)[] places)
    {
        var body = new byte[8 + 6 * 8];
        foreach (var ((id, value), at) in places.Select((place, at) => (place, at)))
        {
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8 + 8 * at), id);
            BinaryPrimitives.WriteSingleLittleEndian(body.AsSpan(12 + 8 * at), value);
        }
        return body;
    }

    [Fact]
    public void TheNumberGoesWhereTheGameLosesNothing()
    {
        const uint ours = 77;
        void Puts((uint, float)[] before, (uint, float)[] after, bool put = true)
        {
            var body = Body(before);
            Assert.Equal(put, Numbers.Put(ref body[0], ours, 3));
            Assert.Equal(Body(after), body);
            Assert.Equal(put, Numbers.Has(ref body[0], ours, 3));
            Assert.False(Numbers.Has(ref body[0], ours, 4));
        }
        Puts([(5, 1), (6, 2)], [(5, 1), (6, 2), (ours, 3)]);
        Puts([(5, 1), (ours, 9), (6, 2)], [(5, 1), (ours, 3), (6, 2)]);
        Puts([(5, 1), (PoseNumbers.Spare[1], 2), (6, 2)], [(5, 1), (ours, 3), (6, 2)]);
        // The last place is the game's: it writes the time of day there.
        Puts([(1, 1), (2, 1), (3, 1), (4, 1), (5, 1)], [(1, 1), (2, 1), (3, 1), (4, 1), (5, 1)], put: false);
        Puts([(1, 1), (2, 1), (3, 1), (4, 1), (5, 1), (PoseNumbers.Spare[0], 1)], [(1, 1), (2, 1), (3, 1), (4, 1), (5, 1), (ours, 3)]);

        var gone = Body((5, 1), (ours, 3), (6, 2));
        Numbers.Take(ref gone[0], ours);
        Assert.Equal(Body((5, 1), (6, 2)), gone);
        Numbers.Take(ref gone[0], ours);
        Assert.Equal(Body((5, 1), (6, 2)), gone);
    }

    /// <summary>While somebody aims or strikes the game plays that instead of the pose, and Kiln says no number any more: the crocodile's rider would sit as on a dragon, and the leopard's would walk in her gallop.
    /// While a pose plays Kiln says those that this one has, and we the others, for what is on its way out.</summary>
    [Fact]
    public void WhatKilnDoesntSayIsSaidByUs()
    {
        const uint pose = 41, blow = 42;
        var (whose, gait, seat) = (RiderRoom.WhoseId, Goes.GaitId, Goes.SeatId);
        var layers = new AimLayers(new Dictionary<string, uint>());
        var graph = new AimGraph(new(Action: 0, Plays: 4, Abilities: 0, Shown: 0, Restarts: 4, Events: 8, Event: 8, Counter: 4, Next: 56, Arms: 0, Bow: 1, Staff: 2, Wand: 3, Numbers: Numbers), layers,
            new[] { pose }.ToFrozenSet(), FrozenSet<uint>.Empty, FrozenDictionary<uint, AimCast>.Empty, FrozenDictionary<uint, AimCast>.Empty, Strikes.None);
        static byte[] Plays(uint action, bool plays = true) => [(byte)action, 0, 0, 0, plays ? (byte)1 : (byte)0, 0, 0, 0];
        void Says(byte[] actor, PoseSays says, (uint, float)[] before, (uint, float)[] after)
        {
            var body = Body(before);
            Assert.Equal(!before.SequenceEqual(after), graph.Lacks(says, ref actor[0], ref body[0]));
            graph.Write(says, ref actor[0], ref body[0]);
            Assert.Equal(Body(after), body);
            Assert.False(graph.Lacks(says, ref actor[0], ref body[0]));
        }
        var goes = new PoseSays(3, 90, 60, 2);
        // Kiln says whose it is, and the gait before it is still on its way out.
        Says(Plays(pose), goes with { Own = 0 }, [(whose, 3)], [(whose, 3), (gait, 90), (seat, 60)]);
        // In a gait it says these two, and we whose it is.
        Says(Plays(pose), goes, [(gait, 60), (seat, 60)], [(gait, 60), (seat, 60), (whose, 3)]);
        // Sitting still it says one.
        Says(Plays(pose), goes with { Own = 1 }, [(seat, 7)], [(seat, 7), (whose, 3), (gait, 90)]);
        // An aim or a blow ends the pose.
        Says(Plays(blow), goes, [(5, 1)], [(5, 1), (whose, 3), (gait, 90), (seat, 60)]);
        Says(Plays(pose, plays: false), goes, [(5, 1)], [(5, 1), (whose, 3), (gait, 90), (seat, 60)]);
        Says(Plays(blow), goes, [(whose, 4), (gait, 90), (seat, 60)], [(whose, 3), (gait, 90), (seat, 60)]);
        Says(Plays(blow), goes, [(whose, 3), (gait, 90), (seat, 60)], [(whose, 3), (gait, 90), (seat, 60)]);
        // Three of the game's that nothing reads are there in every player: ours go over them.
        Says(Plays(blow), goes, [(PoseNumbers.Spare[0], 1), (5, 1), (PoseNumbers.Spare[1], 1), (PoseNumbers.Spare[2], 1)], [(whose, 3), (5, 1), (gait, 90), (seat, 60)]);
        // 0 is as good as none: into the walk, straight, and on a horse again.
        Says(Plays(blow), goes with { Gait = 0, Seat = 0 }, [(whose, 3), (gait, 90), (seat, 60)], [(whose, 3)]);
        Says(Plays(blow), default, [(5, 1), (whose, 4), (gait, 90), (seat, 60)], [(5, 1)]);
        Says(Plays(blow), default, [(5, 1)], [(5, 1)]);
        Assert.False((graph with { At = graph.At with { Numbers = null } }).Lacks(goes, ref Plays(blow)[0], ref Body()[0]));
    }

    [Fact]
    public void ARidersOwnGameHearsWhoseItIs()
    {
        var told = new AimTold(1, 2, 3, 4, AimArms.Wand, new(5, 90, 1440 - 60, 2));
        Assert.All(new[] { told, told with { Says = new(4, 0, -60, 1), Again = 200 }, AimTold.Off }, one =>
        {
            var writer = new NetWriter();
            new RiderShowsMessage(new EntityId(9), one).Encode(writer);
            var reader = new NetReader(writer.ToArray());
            Assert.Equal(new RiderShowsMessage(new EntityId(9), one), RiderShowsMessage.Decode(ref reader));
        });
        Assert.NotEqual(told, told with { Says = told.Says with { Gait = 60 } });
        Assert.Equal(default, AimTold.Off.Says);
    }
}
